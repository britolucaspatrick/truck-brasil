using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TruckBrasil.UI
{
    /// <summary>
    /// Multi-touch friendly hold button for mobile pedals and steering.
    /// </summary>
    public class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private Image m_targetImage;
        [SerializeField] private Color m_normalColor = new Color(0.12f, 0.16f, 0.22f, 0.85f);
        [SerializeField] private Color m_pressedColor = new Color(0.22f, 0.55f, 0.85f, 0.95f);

        public bool IsPressed { get; private set; }

        public void ConfigureColors(Image image, Color normal, Color pressed)
        {
            m_targetImage = image;
            m_normalColor = normal;
            m_pressedColor = pressed;
            if (m_targetImage != null)
            {
                m_targetImage.color = m_normalColor;
            }
        }

        private void Awake()
        {
            if (m_targetImage == null)
            {
                m_targetImage = GetComponent<Image>();
            }
            if (m_targetImage != null)
            {
                m_targetImage.color = m_normalColor;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            SetPressed(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            SetPressed(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SetPressed(false);
        }

        private void OnDisable()
        {
            SetPressed(false);
        }

        private void SetPressed(bool pressed)
        {
            IsPressed = pressed;
            if (m_targetImage != null)
            {
                m_targetImage.color = pressed ? m_pressedColor : m_normalColor;
            }
        }
    }
}
