package com.monitorx.phone.net

import org.json.JSONObject

data class StreamConfig(
    val width: Int,
    val height: Int,
    val fps: Int,
    val bitrateKbps: Int,
    val streamOn: Boolean,
) {
    companion object {
        fun from(json: JSONObject) = StreamConfig(
            json.optInt("width"), json.optInt("height"), json.optInt("fps", 60),
            json.optInt("bitrateKbps"), json.optBoolean("streamOn", true),
        )
    }
}

data class CameraControl(
    val on: Boolean,
    val facing: String,
    val width: Int,
    val height: Int,
    val fps: Int,
    val quality: Int,
) {
    companion object {
        fun from(json: JSONObject) = CameraControl(
            json.optBoolean("on"), json.optString("facing", "back"),
            json.optInt("width", 1280), json.optInt("height", 720),
            json.optInt("fps", 30), json.optInt("quality", 70),
        )
    }
}

/** A PC found on the local network by [Discovery]. */
data class DiscoveredPc(val name: String, val host: String, val port: Int, val lastSeen: Long)
