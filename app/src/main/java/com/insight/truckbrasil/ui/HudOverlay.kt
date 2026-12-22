package com.insight.truckbrasil.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.systemGestureExclusion
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.insight.truckbrasil.render.TimeOfDay
import com.insight.truckbrasil.sim.CameraMode
import com.insight.truckbrasil.sim.TelemetrySnapshot
import com.insight.truckbrasil.ui.theme.AccentAmber
import com.insight.truckbrasil.ui.theme.AccentCrimson
import com.insight.truckbrasil.ui.theme.AccentEmerald
import com.insight.truckbrasil.ui.theme.HudTextMuted
import com.insight.truckbrasil.ui.theme.HudTextPrimary
import com.insight.truckbrasil.ui.theme.PanelSurface
import kotlin.math.roundToInt

@Composable
fun HudOverlay(
    telemetry: TelemetrySnapshot,
    fps: Int,
    cameraMode: CameraMode,
    timeOfDay: TimeOfDay,
    engineRunning: Boolean,
    audioEnabled: Boolean,
    handbrakeOn: Boolean,
    exitHintVisible: Boolean,
    onCycleCamera: () -> Unit,
    onCycleTimeOfDay: () -> Unit,
    onToggleEngine: () -> Unit,
    onToggleAudio: () -> Unit,
    onToggleHandbrake: () -> Unit,
    onSteerLeftChanged: (Boolean) -> Unit,
    onSteerRightChanged: (Boolean) -> Unit,
    onThrottleChanged: (Boolean) -> Unit,
    onBrakeChanged: (Boolean) -> Unit,
    modifier: Modifier = Modifier
) {
    Box(
        modifier = modifier
            .fillMaxSize()
            .padding(horizontal = 20.dp, vertical = 14.dp)
    ) {
        // Top telemetry & quick-action bar.
        Row(
            modifier = Modifier
                .fillMaxWidth()
                .align(Alignment.TopCenter),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.Top
        ) {
            TelemetryCluster(telemetry = telemetry)

            Row(
                horizontalArrangement = Arrangement.spacedBy(8.dp),
                verticalAlignment = Alignment.CenterVertically
            ) {
                Surface(
                    shape = RoundedCornerShape(10.dp),
                    color = PanelSurface
                ) {
                    Text(
                        text = "$fps FPS",
                        color = AccentEmerald,
                        fontSize = 12.sp,
                        fontWeight = FontWeight.Bold,
                        fontFamily = FontFamily.Monospace,
                        modifier = Modifier.padding(horizontal = 10.dp, vertical = 7.dp)
                    )
                }

                HudActionButton(
                    label = timeOfDay.label,
                    active = timeOfDay != TimeOfDay.DAY,
                    activeColor = AccentAmber,
                    onClick = onCycleTimeOfDay
                )
                HudActionButton(
                    label = cameraMode.label,
                    active = false,
                    onClick = onCycleCamera
                )
                HudActionButton(
                    label = if (engineRunning) "MOTOR ON" else "MOTOR OFF",
                    active = engineRunning,
                    activeColor = AccentEmerald,
                    onClick = onToggleEngine
                )
                HudActionButton(
                    label = if (audioEnabled) "ÁUDIO ON" else "MUDO",
                    active = audioEnabled,
                    activeColor = AccentAmber,
                    onClick = onToggleAudio
                )
            }
        }

        // Bottom-left steering controls.
        Row(
            modifier = Modifier
                .align(Alignment.BottomStart)
                .systemGestureExclusion(),
            horizontalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            HoldControlPad(
                label = "◄",
                subLabel = "ESQ",
                widthDp = 82,
                heightDp = 76,
                accentColor = AccentAmber,
                onPressedChange = onSteerLeftChanged
            )
            HoldControlPad(
                label = "►",
                subLabel = "DIR",
                widthDp = 82,
                heightDp = 76,
                accentColor = AccentAmber,
                onPressedChange = onSteerRightChanged
            )
        }

        // Bottom-right pedals & parking brake.
        Row(
            modifier = Modifier
                .align(Alignment.BottomEnd)
                .systemGestureExclusion(),
            horizontalArrangement = Arrangement.spacedBy(12.dp),
            verticalAlignment = Alignment.Bottom
        ) {
            Surface(
                onClick = onToggleHandbrake,
                shape = RoundedCornerShape(12.dp),
                color = if (handbrakeOn) AccentCrimson.copy(alpha = 0.85f) else PanelSurface,
                modifier = Modifier
                    .width(66.dp)
                    .height(64.dp)
                    .border(
                        width = 1.dp,
                        color = if (handbrakeOn) AccentCrimson else Color.White.copy(alpha = 0.25f),
                        shape = RoundedCornerShape(12.dp)
                    )
            ) {
                Box(contentAlignment = Alignment.Center) {
                    Text(
                        text = if (handbrakeOn) "P ON" else "EST.",
                        color = HudTextPrimary,
                        fontSize = 12.sp,
                        fontWeight = FontWeight.Bold
                    )
                }
            }

            HoldControlPad(
                label = "FREIO",
                subLabel = "AR / RÉ",
                widthDp = 78,
                heightDp = 96,
                accentColor = AccentCrimson,
                onPressedChange = onBrakeChanged
            )

            HoldControlPad(
                label = "ACEL.",
                subLabel = "DIESEL",
                widthDp = 86,
                heightDp = 124,
                accentColor = AccentEmerald,
                onPressedChange = onThrottleChanged
            )
        }

        if (exitHintVisible) {
            Surface(
                shape = RoundedCornerShape(12.dp),
                color = PanelSurface,
                modifier = Modifier
                    .align(Alignment.BottomCenter)
                    .padding(bottom = 16.dp)
                    .border(
                        width = 1.dp,
                        color = Color.White.copy(alpha = 0.25f),
                        shape = RoundedCornerShape(12.dp)
                    )
            ) {
                Text(
                    text = "Pressione Voltar novamente para sair",
                    color = HudTextPrimary,
                    fontSize = 12.sp,
                    fontWeight = FontWeight.SemiBold,
                    modifier = Modifier.padding(horizontal = 14.dp, vertical = 8.dp)
                )
            }
        }
    }
}

@Composable
private fun TelemetryCluster(telemetry: TelemetrySnapshot) {
    Column(
        modifier = Modifier
            .clip(RoundedCornerShape(14.dp))
            .background(PanelSurface)
            .border(1.dp, Color.White.copy(alpha = 0.14f), RoundedCornerShape(14.dp))
            .padding(horizontal = 14.dp, vertical = 10.dp)
    ) {
        Row(verticalAlignment = Alignment.Bottom) {
            Text(
                text = telemetry.displaySpeedKmh.toString().padStart(2, '0'),
                color = HudTextPrimary,
                fontSize = 30.sp,
                fontWeight = FontWeight.Black,
                fontFamily = FontFamily.Monospace
            )
            Spacer(modifier = Modifier.width(4.dp))
            Text(
                text = "km/h",
                color = HudTextMuted,
                fontSize = 12.sp,
                modifier = Modifier.padding(bottom = 5.dp)
            )
            Spacer(modifier = Modifier.width(14.dp))
            Box(
                modifier = Modifier
                    .clip(RoundedCornerShape(8.dp))
                    .background(AccentAmber)
                    .padding(horizontal = 10.dp, vertical = 4.dp)
            ) {
                Text(
                    text = telemetry.gearLabel,
                    color = Color.Black,
                    fontSize = 18.sp,
                    fontWeight = FontWeight.ExtraBold,
                    fontFamily = FontFamily.Monospace
                )
            }
        }

        Spacer(modifier = Modifier.height(6.dp))

        LinearProgressIndicator(
            progress = { telemetry.rpmNormalized },
            modifier = Modifier
                .width(176.dp)
                .height(6.dp)
                .clip(RoundedCornerShape(3.dp)),
            color = if (telemetry.rpm > 1800f) AccentCrimson else AccentAmber,
            trackColor = Color.White.copy(alpha = 0.18f)
        )

        Spacer(modifier = Modifier.height(5.dp))

        Row(
            modifier = Modifier.width(176.dp),
            horizontalArrangement = Arrangement.SpaceBetween
        ) {
            Text(
                text = "${telemetry.rpm.roundToInt()} RPM",
                color = HudTextMuted,
                fontSize = 11.sp,
                fontFamily = FontFamily.Monospace
            )
            Text(
                text = "AR ${"%.1f".format(telemetry.airPressureBar)} bar",
                color = HudTextMuted,
                fontSize = 11.sp,
                fontFamily = FontFamily.Monospace
            )
        }
    }
}

@Composable
private fun HudActionButton(
    label: String,
    active: Boolean,
    activeColor: Color = AccentAmber,
    onClick: () -> Unit
) {
    Surface(
        shape = RoundedCornerShape(10.dp),
        color = if (active) activeColor.copy(alpha = 0.25f) else PanelSurface,
        modifier = Modifier.border(
            width = 1.dp,
            color = if (active) activeColor else Color.White.copy(alpha = 0.20f),
            shape = RoundedCornerShape(10.dp)
        )
    ) {
        TextButton(
            onClick = onClick,
            colors = ButtonDefaults.textButtonColors(contentColor = HudTextPrimary)
        ) {
            Text(
                text = label,
                fontSize = 11.sp,
                fontWeight = FontWeight.Bold
            )
        }
    }
}

@Composable
private fun HoldControlPad(
    label: String,
    subLabel: String,
    widthDp: Int,
    heightDp: Int,
    accentColor: Color,
    onPressedChange: (Boolean) -> Unit
) {
    var pressed by remember { mutableStateOf(false) }
    val currentOnPressedChange by rememberUpdatedState(onPressedChange)

    Box(
        modifier = Modifier
            .width(widthDp.dp)
            .height(heightDp.dp)
            .clip(RoundedCornerShape(14.dp))
            .background(if (pressed) accentColor.copy(alpha = 0.72f) else PanelSurface)
            .border(
                width = 1.5.dp,
                color = if (pressed) accentColor else Color.White.copy(alpha = 0.25f),
                shape = RoundedCornerShape(14.dp)
            )
            .pointerInput(Unit) {
                awaitEachGesture {
                    val down = awaitFirstDown(requireUnconsumed = false)
                    val pointerId = down.id
                    pressed = true
                    currentOnPressedChange(true)
                    try {
                        do {
                            val event = awaitPointerEvent()
                            val tracked = event.changes.firstOrNull { it.id == pointerId }
                        } while (tracked != null && tracked.pressed)
                    } finally {
                        pressed = false
                        currentOnPressedChange(false)
                    }
                }
            },
        contentAlignment = Alignment.Center
    ) {
        Column(horizontalAlignment = Alignment.CenterHorizontally) {
            Text(
                text = label,
                color = HudTextPrimary,
                fontSize = 16.sp,
                fontWeight = FontWeight.ExtraBold
            )
            Text(
                text = subLabel,
                color = HudTextMuted,
                fontSize = 10.sp,
                fontWeight = FontWeight.SemiBold
            )
        }
    }
}
