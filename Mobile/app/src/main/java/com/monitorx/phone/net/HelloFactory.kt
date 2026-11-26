package com.monitorx.phone.net

import android.content.Context
import android.hardware.display.DisplayManager
import android.os.Build
import android.util.DisplayMetrics
import android.view.Display
import org.json.JSONObject

object HelloFactory {
    /**
     * Describes this phone to the PC. Uses the REAL screen size (including the area under the
     * navigation bar and notch) because the monitor view is full screen. Reported as landscape.
     */
    fun build(context: Context, pin: String): ByteArray {
        val m = realMetrics(context)
        val json = JSONObject()
            .put("device", Build.DEVICE)
            .put("model", "${Build.MANUFACTURER} ${Build.MODEL}")
            .put("screenWidth", maxOf(m.widthPixels, m.heightPixels))
            .put("screenHeight", minOf(m.widthPixels, m.heightPixels))
            .put("density", m.densityDpi)
            .put("appVersion", "1.0.0")
            .put("pin", pin)
        return json.toString().toByteArray(Charsets.UTF_8)
    }

    @Suppress("DEPRECATION")
    private fun realMetrics(context: Context): DisplayMetrics {
        val m = DisplayMetrics()
        val dm = context.getSystemService(Context.DISPLAY_SERVICE) as DisplayManager
        val display = dm.getDisplay(Display.DEFAULT_DISPLAY)
        if (display != null) display.getRealMetrics(m) else m.setTo(context.resources.displayMetrics)
        return m
    }
}
