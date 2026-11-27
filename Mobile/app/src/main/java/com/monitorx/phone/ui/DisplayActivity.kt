package com.monitorx.phone.ui

import android.Manifest
import android.annotation.SuppressLint
import android.content.pm.PackageManager
import android.net.wifi.WifiManager
import android.os.BatteryManager
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.Gravity
import android.view.MotionEvent
import android.view.SurfaceHolder
import android.view.SurfaceView
import android.view.View
import android.view.WindowManager
import android.widget.FrameLayout
import android.widget.TextView
import androidx.activity.OnBackPressedCallback
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.core.content.ContextCompat
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import com.monitorx.phone.R
import com.monitorx.phone.camera.CameraStreamer
import com.monitorx.phone.net.CameraControl
import com.monitorx.phone.net.Link
import com.monitorx.phone.video.DisplayController

/** Full-screen monitor: shows the PC video, sends touches back, and runs the camera when the PC asks. */
class DisplayActivity : AppCompatActivity(), SurfaceHolder.Callback, Link.Listener {
    private val ui = Handler(Looper.getMainLooper())
    private lateinit var container: FrameLayout
    private lateinit var surfaceView: SurfaceView
    private lateinit var overlay: TextView
    private lateinit var controller: DisplayController
    private lateinit var camera: CameraStreamer
    private var pendingCamera: CameraControl? = null
    private var wifiLock: WifiManager.WifiLock? = null
    private var videoW = 0
    private var videoH = 0

    private val cameraPermission = registerForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
        val ctl = pendingCamera
        if (granted && ctl != null) camera.apply(ctl)
        else if (!granted) overlay.apply { text = "Camera permission denied on the phone."; visibility = View.VISIBLE }
    }

    private val statsTask = object : Runnable {
        override fun run() {
            sendStats()
            ui.postDelayed(this, 2000)
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_display)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {
            // Draw under the notch / camera cut-out too, so the picture really fills the screen.
            window.attributes = window.attributes.apply {
                layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
            }
        }

        WindowCompat.setDecorFitsSystemWindows(window, false)
        WindowInsetsControllerCompat(window, window.decorView).apply {
            hide(WindowInsetsCompat.Type.systemBars())
            systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        }

        container = findViewById(R.id.container)
        surfaceView = findViewById(R.id.surface)
        overlay = findViewById(R.id.overlay)
        camera = CameraStreamer(this)

        controller = DisplayController(
            onFirstFrame = { ui.post { overlay.visibility = View.GONE } },
            onVideoSize = { w, h -> ui.post { fitSurface(w, h) } },
            onStreamOn = { on ->
                ui.post {
                    if (!on) {
                        overlay.text = "Display is OFF on the PC"
                        overlay.visibility = View.VISIBLE
                    } else if (overlay.visibility == View.VISIBLE) {
                        overlay.text = "Waiting for the PC…"
                    }
                }
            },
        )

        surfaceView.holder.addCallback(this)
        surfaceView.setOnTouchListener { v, e -> onTouch(v, e) }

        onBackPressedDispatcher.addCallback(this, object : OnBackPressedCallback(true) {
            override fun handleOnBackPressed() {
                Link.disconnect()
                finish()
            }
        })

        // The camera/video info may have arrived before this screen opened.
        Link.config?.let { controller.onConfig(it) }
        Link.cameraControl?.let { handleCamera(it) }
    }

    override fun onStart() {
        super.onStart()
        holdWifiLowLatency()
        Link.addListener(controller)
        Link.addListener(this)
        ui.postDelayed(statsTask, 2000)
        if (Link.state != Link.State.CONNECTED) finish()
    }

    /**
     * Android normally puts Wi-Fi to sleep between packets to save power, which adds tens of milliseconds
     * of jitter. While the monitor is on screen, ask for the low-latency Wi-Fi mode.
     */
    private fun holdWifiLowLatency() {
        if (wifiLock?.isHeld == true) return
        val wifi = applicationContext.getSystemService(WIFI_SERVICE) as? WifiManager ?: return
        val mode = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) WifiManager.WIFI_MODE_FULL_LOW_LATENCY
        else @Suppress("DEPRECATION") WifiManager.WIFI_MODE_FULL_HIGH_PERF
        wifiLock = wifi.createWifiLock(mode, "monitorx").apply {
            setReferenceCounted(false)
            try { acquire() } catch (_: Exception) {}
        }
    }

    private fun releaseWifiLock() {
        try { if (wifiLock?.isHeld == true) wifiLock?.release() } catch (_: Exception) {}
        wifiLock = null
    }

    override fun onStop() {
        super.onStop()
        releaseWifiLock()
        Link.removeListener(controller)
        Link.removeListener(this)
        ui.removeCallbacks(statsTask)
    }

    override fun onDestroy() {
        super.onDestroy()
        controller.stopDecoder()
        camera.release()
    }

    // ---- connection events ----

    override fun onState(state: Link.State, message: String) {
        if (state == Link.State.IDLE) finish()
    }

    override fun onCameraControl(control: CameraControl) {
        ui.post { handleCamera(control) }
    }

    private fun handleCamera(control: CameraControl) {
        pendingCamera = control
        if (!control.on) { camera.stop(); return }
        if (ContextCompat.checkSelfPermission(this, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) camera.apply(control)
        else cameraPermission.launch(Manifest.permission.CAMERA)
    }

    // ---- surface ----

    override fun surfaceCreated(holder: SurfaceHolder) = controller.setSurface(holder.surface)

    override fun surfaceChanged(holder: SurfaceHolder, format: Int, width: Int, height: Int) {}

    override fun surfaceDestroyed(holder: SurfaceHolder) = controller.setSurface(null)

    /** Shows the video as large as possible without stretching it. */
    private fun fitSurface(w: Int, h: Int) {
        videoW = w
        videoH = h
        container.post {
            val cw = container.width
            val ch = container.height
            if (cw == 0 || ch == 0 || w == 0 || h == 0) return@post
            val scale = minOf(cw.toFloat() / w, ch.toFloat() / h)
            surfaceView.layoutParams = FrameLayout.LayoutParams((w * scale).toInt(), (h * scale).toInt(), Gravity.CENTER)
        }
    }

    // ---- touch + stats ----

    @SuppressLint("ClickableViewAccessibility")
    private fun onTouch(v: View, e: MotionEvent): Boolean {
        val action = when (e.actionMasked) {
            MotionEvent.ACTION_DOWN -> "down"
            MotionEvent.ACTION_MOVE -> "move"
            MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> "up"
            else -> return true
        }
        val x = (e.getX(0) / v.width).coerceIn(0f, 1f)
        val y = (e.getY(0) / v.height).coerceIn(0f, 1f)
        Link.sendTouch(action, x, y)
        return true
    }

    private fun sendStats() {
        val stats = controller.stats() ?: return
        val battery = (getSystemService(BATTERY_SERVICE) as BatteryManager).getIntProperty(BatteryManager.BATTERY_PROPERTY_CAPACITY)
        Link.sendStats(stats.fps, stats.decodeMs, battery, stats.dropped)
    }
}
