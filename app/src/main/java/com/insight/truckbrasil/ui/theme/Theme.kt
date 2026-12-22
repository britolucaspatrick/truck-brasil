package com.insight.truckbrasil.ui.theme

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

val AsphaltDark = Color(0xFF0D1117)
val PanelSurface = Color(0xB8111827)
val AccentAmber = Color(0xFFF59E0B)
val AccentEmerald = Color(0xFF10B981)
val AccentCrimson = Color(0xFFEF4444)
val HighwayBlue = Color(0xFF2563EB)
val HudTextPrimary = Color(0xFFF9FAFB)
val HudTextMuted = Color(0xFF9CA3AF)

private val TruckBrasilDarkColors = darkColorScheme(
    primary = AccentAmber,
    secondary = HighwayBlue,
    background = AsphaltDark,
    surface = PanelSurface,
    onPrimary = Color.Black,
    onBackground = HudTextPrimary,
    onSurface = HudTextPrimary
)

@Composable
fun TruckBrasilTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = TruckBrasilDarkColors,
        content = content
    )
}
