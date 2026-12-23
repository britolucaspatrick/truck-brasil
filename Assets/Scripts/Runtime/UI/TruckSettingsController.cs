using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using TruckBrasil.Core;

namespace TruckBrasil.UI
{
    [Serializable]
    public class ReleaseNoteEntry
    {
        public string author;
        public string summary;
    }

    [Serializable]
    public class ReleaseVersionGroup
    {
        public string version;
        public string date;
        public string title;
        public ReleaseNoteEntry[] entries;
    }

    [Serializable]
    public class CommunityReleaseNotesData
    {
        public string repository;
        public string appVersion;
        public ReleaseVersionGroup[] releases;
    }

    [Serializable]
    public class GitHubCommitWrapper
    {
        public GitHubCommitItem[] items;
    }

    [Serializable]
    public class GitHubCommitItem
    {
        public string sha;
        public GitHubCommitDetail commit;
        public GitHubUser author;
    }

    [Serializable]
    public class GitHubCommitDetail
    {
        public string message;
        public GitHubCommitAuthor author;
    }

    [Serializable]
    public class GitHubCommitAuthor
    {
        public string name;
        public string date;
    }

    [Serializable]
    public class GitHubUser
    {
        public string login;
    }

    /// <summary>
    /// Controla a area de Configuracoes (icone de engrenagem no canto superior direito)
    /// com Release Notes da Comunidade e creditos aos contribuidores por @handle do GitHub.
    /// Carrega notas offline embutidas em Resources/Community/release_notes.json e
    /// sincroniza commits ao vivo da API publica do GitHub quando ha internet.
    /// </summary>
    public class TruckSettingsController : MonoBehaviour
    {
        private const string DefaultRepository = "britolucaspatrick/truck-brasil";
        private const string ReleaseNotesResourcePath = "Community/release_notes";

        [Header("Settings UI References")]
        [SerializeField] private Button m_openSettingsButton;
        [SerializeField] private GameObject m_settingsOverlay;
        [SerializeField] private Button m_closeSettingsButton;
        [SerializeField] private Button m_refreshNotesButton;
        [SerializeField] private Text m_statusText;
        [SerializeField] private Text m_contributorsText;
        [SerializeField] private Text m_releaseNotesBodyText;
        [SerializeField] private ScrollRect m_notesScrollRect;
        [SerializeField] private Button m_settingsAudioToggleButton;
        [SerializeField] private Text m_settingsAudioLabel;

        private CommunityReleaseNotesData m_bundledData;
        private GitHubCommitItem[] m_liveCommits;
        private string m_repository = DefaultRepository;
        private bool m_hasSyncedLive;
        private bool m_isFetching;

        private void Start()
        {
            if (m_openSettingsButton != null)
            {
                m_openSettingsButton.onClick.AddListener(OpenSettings);
            }

            if (m_closeSettingsButton != null)
            {
                m_closeSettingsButton.onClick.AddListener(CloseSettings);
            }

            if (m_refreshNotesButton != null)
            {
                m_refreshNotesButton.onClick.AddListener(RefreshFromGitHub);
            }

            if (m_settingsAudioToggleButton != null)
            {
                m_settingsAudioToggleButton.onClick.AddListener(ToggleAudio);
            }

            if (m_settingsOverlay != null)
            {
                m_settingsOverlay.SetActive(false);
            }

            LoadBundledReleaseNotes();
            RefreshAudioLabel();
            RenderReleaseNotes();

            if (m_statusText != null)
            {
                m_statusText.text = $"NOTAS LOCAIS  |  {m_repository}";
            }
        }

        public void OpenSettings()
        {
            if (m_settingsOverlay != null)
            {
                m_settingsOverlay.SetActive(true);
            }

            RefreshAudioLabel();
            ResetScrollToTop();

            if (!m_hasSyncedLive && !m_isFetching)
            {
                RefreshFromGitHub();
            }
        }

        public void CloseSettings()
        {
            if (m_settingsOverlay != null)
            {
                m_settingsOverlay.SetActive(false);
            }
        }

        public void RefreshFromGitHub()
        {
            if (m_isFetching) return;
            StartCoroutine(FetchGitHubCommitsCoroutine());
        }

        private void ToggleAudio()
        {
            GamePreferences.AudioEnabled = !GamePreferences.AudioEnabled;
            RefreshAudioLabel();
        }

        private void RefreshAudioLabel()
        {
            if (m_settingsAudioLabel != null)
            {
                m_settingsAudioLabel.text = GamePreferences.AudioEnabled ? "SOM: ON" : "SOM: OFF";
            }
        }

        private void ResetScrollToTop()
        {
            if (m_notesScrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                m_notesScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void LoadBundledReleaseNotes()
        {
            TextAsset jsonAsset = Resources.Load<TextAsset>(ReleaseNotesResourcePath);
            if (jsonAsset == null || string.IsNullOrWhiteSpace(jsonAsset.text))
            {
                m_bundledData = null;
                return;
            }

            try
            {
                m_bundledData = JsonUtility.FromJson<CommunityReleaseNotesData>(jsonAsset.text);
                if (m_bundledData != null && !string.IsNullOrWhiteSpace(m_bundledData.repository))
                {
                    m_repository = m_bundledData.repository.Trim();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[TruckSettings] Falha ao ler release_notes.json: {ex.Message}");
                m_bundledData = null;
            }
        }

        private IEnumerator FetchGitHubCommitsCoroutine()
        {
            m_isFetching = true;
            if (m_statusText != null)
            {
                m_statusText.text = "SINCRONIZANDO COM GITHUB...";
            }

            string url = $"https://api.github.com/repos/{m_repository}/commits?per_page=15";
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.SetRequestHeader("User-Agent", "TruckBrasil-UnityApp");
                request.timeout = 8;

                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success && request.downloadHandler != null)
                {
                    string rawJson = request.downloadHandler.text;
                    try
                    {
                        string wrappedJson = "{\"items\":" + rawJson + "}";
                        GitHubCommitWrapper wrapper = JsonUtility.FromJson<GitHubCommitWrapper>(wrappedJson);
                        if (wrapper != null && wrapper.items != null && wrapper.items.Length > 0)
                        {
                            m_liveCommits = wrapper.items;
                            m_hasSyncedLive = true;
                            RenderReleaseNotes();
                            ResetScrollToTop();
                            if (m_statusText != null)
                            {
                                m_statusText.text = $"ATUALIZADO DO GITHUB  |  {m_repository}";
                            }
                        }
                        else
                        {
                            SetOfflineStatus();
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[TruckSettings] Erro ao interpretar commits do GitHub: {ex.Message}");
                        SetOfflineStatus();
                    }
                }
                else
                {
                    SetOfflineStatus();
                }
            }

            m_isFetching = false;
        }

        private void SetOfflineStatus()
        {
            if (m_statusText != null)
            {
                m_statusText.text = $"MODO OFFLINE (NOTAS LOCAIS)  |  {m_repository}";
            }
        }

        private void RenderReleaseNotes()
        {
            StringBuilder body = new StringBuilder();
            HashSet<string> uniqueHandles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> orderedHandles = new List<string>();

            // Secao ao vivo do GitHub (quando sincronizado)
            if (m_liveCommits != null && m_liveCommits.Length > 0)
            {
                body.AppendLine("<color=#F5B829><b>COMUNIDADE GITHUB (AO VIVO)</b></color>");
                for (int i = 0; i < m_liveCommits.Length; i++)
                {
                    GitHubCommitItem item = m_liveCommits[i];
                    if (item == null || item.commit == null) continue;

                    string handle = ResolveGitHubHandle(item);
                    RegisterHandle(handle, uniqueHandles, orderedHandles);

                    string date = FormatIsoDate(item.commit.author != null ? item.commit.author.date : string.Empty);
                    string summary = ExtractFirstLine(item.commit.message);

                    if (!string.IsNullOrEmpty(date))
                    {
                        body.AppendLine($"  • <color=#29CCF5><b>{EscapeRichText(handle)}</b></color> <color=#99AFC7>({date})</color> — {EscapeRichText(summary)}");
                    }
                    else
                    {
                        body.AppendLine($"  • <color=#29CCF5><b>{EscapeRichText(handle)}</b></color> — {EscapeRichText(summary)}");
                    }
                }
                body.AppendLine();
            }

            // Secao embutida offline (release_notes.json)
            if (m_bundledData != null && m_bundledData.releases != null && m_bundledData.releases.Length > 0)
            {
                for (int r = 0; r < m_bundledData.releases.Length; r++)
                {
                    ReleaseVersionGroup group = m_bundledData.releases[r];
                    if (group == null) continue;

                    body.AppendLine($"<color=#F5B829><b>{EscapeRichText(group.version)}  •  {EscapeRichText(group.date)}  —  {EscapeRichText(group.title)}</b></color>");
                    if (group.entries != null)
                    {
                        for (int e = 0; e < group.entries.Length; e++)
                        {
                            ReleaseNoteEntry entry = group.entries[e];
                            if (entry == null) continue;

                            string handle = NormalizeHandle(entry.author);
                            RegisterHandle(handle, uniqueHandles, orderedHandles);

                            body.AppendLine($"  • <color=#29CCF5><b>{EscapeRichText(handle)}</b></color> — {EscapeRichText(entry.summary)}");
                        }
                    }
                    body.AppendLine();
                }
            }
            else if (m_liveCommits == null || m_liveCommits.Length == 0)
            {
                body.AppendLine("<color=#99AFC7>Nenhuma nota de versao encontrada no momento.</color>");
            }

            if (m_releaseNotesBodyText != null)
            {
                m_releaseNotesBodyText.supportRichText = true;
                m_releaseNotesBodyText.text = body.ToString().TrimEnd();
            }

            if (m_contributorsText != null)
            {
                m_contributorsText.supportRichText = true;
                if (orderedHandles.Count > 0)
                {
                    StringBuilder credits = new StringBuilder();
                    credits.Append("CREDITOS:  ");
                    for (int i = 0; i < orderedHandles.Count; i++)
                    {
                        if (i > 0) credits.Append("  •  ");
                        credits.Append($"<color=#29CCF5><b>{EscapeRichText(orderedHandles[i])}</b></color>");
                    }
                    m_contributorsText.text = credits.ToString();
                }
                else
                {
                    m_contributorsText.text = "CREDITOS:  <color=#29CCF5><b>@britolucaspatrick</b></color>";
                }
            }
        }

        private static string ResolveGitHubHandle(GitHubCommitItem item)
        {
            if (item.author != null && !string.IsNullOrWhiteSpace(item.author.login))
            {
                return NormalizeHandle(item.author.login);
            }

            if (item.commit != null && item.commit.author != null && !string.IsNullOrWhiteSpace(item.commit.author.name))
            {
                string sanitized = item.commit.author.name.Trim().Replace(" ", string.Empty);
                return NormalizeHandle(sanitized);
            }

            return "@comunidade";
        }

        private static string NormalizeHandle(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "@comunidade";
            string trimmed = raw.Trim();
            return trimmed.StartsWith("@") ? trimmed : "@" + trimmed;
        }

        private static void RegisterHandle(string handle, HashSet<string> set, List<string> ordered)
        {
            if (string.IsNullOrWhiteSpace(handle)) return;
            if (set.Add(handle))
            {
                ordered.Add(handle);
            }
        }

        private static string FormatIsoDate(string iso)
        {
            if (string.IsNullOrWhiteSpace(iso)) return string.Empty;
            string trimmed = iso.Trim();
            return trimmed.Length >= 10 ? trimmed.Substring(0, 10) : trimmed;
        }

        private static string ExtractFirstLine(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return "Atualizacao da comunidade";
            int newlineIdx = message.IndexOfAny(new[] { '\r', '\n' });
            string first = newlineIdx >= 0 ? message.Substring(0, newlineIdx) : message;
            return first.Trim();
        }

        private static string EscapeRichText(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            return input.Replace("<", "\u2039").Replace(">", "\u203A");
        }
    }
}
