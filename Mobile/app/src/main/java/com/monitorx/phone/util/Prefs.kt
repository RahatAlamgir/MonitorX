package com.monitorx.phone.util

import android.content.Context

/** Remembers the last PC address and pairing code. */
class Prefs(context: Context) {
    private val p = context.getSharedPreferences("monitorx", Context.MODE_PRIVATE)

    var host: String
        get() = p.getString("host", "") ?: ""
        set(v) = p.edit().putString("host", v).apply()

    /** Addresses from the last QR scan, comma separated. */
    var hosts: String
        get() = p.getString("hosts", "") ?: ""
        set(v) = p.edit().putString("hosts", v).apply()

    var port: Int
        get() = p.getInt("port", 27183)
        set(v) = p.edit().putInt("port", v).apply()

    var pin: String
        get() = p.getString("pin", "") ?: ""
        set(v) = p.edit().putString("pin", v).apply()
}
