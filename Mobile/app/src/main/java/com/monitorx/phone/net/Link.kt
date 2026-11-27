package com.monitorx.phone.net

import android.content.Context
import android.os.Handler
import android.os.Looper
import com.monitorx.phone.storage.StorageService
import org.json.JSONObject
import java.io.BufferedInputStream
import java.io.DataInputStream
import java.io.IOException
import java.net.InetSocketAddress
import java.net.Socket
import java.nio.ByteBuffer
import java.util.concurrent.CopyOnWriteArraySet

/**
 * The one connection to the PC, shared by all screens.
 * State changes are delivered on the main thread; video/config/camera callbacks arrive on the
 * network thread (keep them quick and thread-safe).
 */
object Link {
    enum class State { IDLE, CONNECTING, CONNECTED }

    interface Listener {
        fun onState(state: State, message: String) {}
        fun onConfig(config: StreamConfig) {}
        fun onVideo(flags: Int, ptsUs: Long, data: ByteArray, offset: Int, length: Int) {}
        fun onCameraControl(control: CameraControl) {}
    }

    private val main = Handler(Looper.getMainLooper())
    private val listeners = CopyOnWriteArraySet<Listener>()
    @Volatile private var connection: Connection? = null
    private var storage: StorageService? = null

    @Volatile var state = State.IDLE
        private set
    @Volatile var lastMessage = "Not connected"
        private set
    @Volatile var pcName = ""
        private set
    @Volatile var config: StreamConfig? = null
        private set
    @Volatile var cameraControl: CameraControl? = null
        private set

    fun addListener(l: Listener) { listeners.add(l) }
    fun removeListener(l: Listener) { listeners.remove(l) }

    /** Where the last Wi-Fi connection went, so a dropped connection can be restored by itself. */
    private data class Target(val hosts: List<String>, val port: Int, val pin: String)
    private var target: Target? = null
    private var userDisconnected = false
    private var retries = 0
    private var appContext: Context? = null

    fun connect(context: Context, host: String, port: Int, pin: String) = connect(context, listOf(host), port, pin)

    /** Called by the user (button, QR scan, USB launch). Tries each address in turn and keeps the first that answers. */
    fun connect(context: Context, hosts: List<String>, port: Int, pin: String) {
        userDisconnected = false
        retries = 0
        startConnect(context, hosts, port, pin)
    }

    private fun startConnect(context: Context, hosts: List<String>, port: Int, pin: String) {
        synchronized(this) {
            if (state != State.IDLE) return
            setState(State.CONNECTING, if (retries > 0) "Reconnecting to ${hosts.first()} ($retries)…" else "Connecting to ${hosts.first()}…")
        }
        val app = context.applicationContext
        appContext = app
        Thread({
            try {
                var socket: Socket? = null
                var lastError: Exception? = null
                for (host in hosts) {
                    val attempt = Socket() // a failed connect closes the socket, so use a fresh one each time
                    try {
                        attempt.tcpNoDelay = true
                        attempt.trafficClass = 0x10          // "low delay" hint to the Wi-Fi router
                        attempt.receiveBufferSize = 256 * 1024
                        attempt.connect(InetSocketAddress(host, port), if (hosts.size > 1) 2500 else 4000)
                        socket = attempt
                        break
                    } catch (e: Exception) {
                        lastError = e
                        try { attempt.close() } catch (_: Exception) {}
                    }
                }
                if (socket == null) throw lastError ?: IOException("No address to connect to")
                socket.soTimeout = 6000
                val input = DataInputStream(BufferedInputStream(socket.getInputStream(), 64 * 1024))
                val output = socket.getOutputStream()

                FrameCodec.write(output, MessageType.HELLO, HelloFactory.build(app, pin))
                val ack = FrameCodec.read(input) ?: throw IOException("The PC closed the connection")
                val json = JSONObject(String(ack.payload, Charsets.UTF_8))
                if (ack.type != MessageType.HELLO_ACK || !json.optBoolean("ok")) {
                    socket.close()
                    throw IOException(json.optString("error", "The PC refused the connection"))
                }
                socket.soTimeout = 0

                pcName = json.optString("pcName", hosts.first())
                config = null
                cameraControl = null
                // Remember Wi-Fi targets (not USB's 127.0.0.1) so we can come back after a dropout.
                target = if (hosts.all { it == "127.0.0.1" }) null else Target(hosts, port, pin)
                retries = 0
                val conn = Connection(socket, input, output, ::dispatch, ::onClosed)
                storage = StorageService(app) { type, payload -> conn.send(type, payload) }
                connection = conn
                conn.start()
                setState(State.CONNECTED, "Connected to $pcName")
            } catch (e: Exception) {
                connection = null
                setState(State.IDLE, "Could not connect: ${e.message ?: e.javaClass.simpleName}")
                if (retries > 0) scheduleReconnect()
            }
        }, "monitorx-connect").start()
    }

    /** After an unexpected Wi-Fi drop, try again every 2 s for about a minute. */
    private fun scheduleReconnect() {
        val t = target ?: return
        val ctx = appContext ?: return
        if (userDisconnected || retries >= 30) return
        retries++
        main.postDelayed({
            if (state == State.IDLE && !userDisconnected) startConnect(ctx, t.hosts, t.port, t.pin)
        }, 2000)
    }

    fun disconnect() {
        userDisconnected = true
        val c = connection
        c?.send(MessageType.BYE)
        c?.close()
    }

    // ---- sending ----

    fun send(type: Int, payload: ByteArray = ByteArray(0)) { connection?.send(type, payload) }

    fun sendTouch(action: String, x: Float, y: Float) {
        val json = JSONObject().put("action", action).put("x", x.toDouble()).put("y", y.toDouble())
        send(MessageType.TOUCH, json.toString().toByteArray(Charsets.UTF_8))
    }

    fun sendStats(fps: Int, decodeMs: Int, battery: Int, dropped: Int) {
        val json = JSONObject().put("fps", fps).put("decodeMs", decodeMs).put("battery", battery).put("dropped", dropped)
        send(MessageType.STATS, json.toString().toByteArray(Charsets.UTF_8))
    }

    /** Camera frames are dropped when the link is slow instead of piling up. */
    fun sendCameraFrame(rotationQuarterTurns: Int, jpeg: ByteArray) {
        val c = connection ?: return
        if (c.queuedFrames > 3) return
        val payload = ByteArray(jpeg.size + 1)
        payload[0] = rotationQuarterTurns.toByte()
        System.arraycopy(jpeg, 0, payload, 1, jpeg.size)
        c.send(MessageType.CAMERA_FRAME, payload)
    }

    // ---- receiving (network thread) ----

    private fun dispatch(frame: Frame) {
        when (frame.type) {
            MessageType.CONFIG -> {
                val cfg = StreamConfig.from(JSONObject(String(frame.payload, Charsets.UTF_8)))
                config = cfg
                listeners.forEach { it.onConfig(cfg) }
            }
            MessageType.VIDEO -> {
                if (frame.payload.size <= 9) return
                val flags = frame.payload[0].toInt() and 0xFF
                val pts = ByteBuffer.wrap(frame.payload, 1, 8).long
                listeners.forEach { it.onVideo(flags, pts, frame.payload, 9, frame.payload.size - 9) }
            }
            MessageType.CAMERA_CONTROL -> {
                val ctl = CameraControl.from(JSONObject(String(frame.payload, Charsets.UTF_8)))
                cameraControl = ctl
                listeners.forEach { it.onCameraControl(ctl) }
            }
            MessageType.PING -> send(MessageType.PONG, frame.payload) // echo the timestamp so the PC can measure ping
            else -> storage?.handle(frame.type, frame.payload)
        }
    }

    private fun onClosed(c: Connection) {
        if (connection !== c) return
        connection = null
        storage?.close()
        storage = null
        config = null
        cameraControl = null
        val lost = !userDisconnected && target != null
        setState(State.IDLE, if (lost) "Connection lost. Reconnecting…" else "Disconnected")
        if (lost) main.post { scheduleReconnect() }
    }

    private fun setState(newState: State, message: String) {
        state = newState
        lastMessage = message
        main.post { listeners.forEach { it.onState(newState, message) } }
    }
}
