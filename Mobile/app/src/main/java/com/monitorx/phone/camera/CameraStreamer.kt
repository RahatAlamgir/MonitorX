package com.monitorx.phone.camera

import android.graphics.ImageFormat
import android.graphics.Rect
import android.graphics.YuvImage
import android.os.SystemClock
import android.util.Size
import androidx.appcompat.app.AppCompatActivity
import androidx.camera.core.CameraSelector
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.ImageProxy
import androidx.camera.core.resolutionselector.ResolutionSelector
import androidx.camera.core.resolutionselector.ResolutionStrategy
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.core.content.ContextCompat
import com.monitorx.phone.net.CameraControl
import com.monitorx.phone.net.Link
import java.io.ByteArrayOutputStream
import java.util.concurrent.ExecutorService
import java.util.concurrent.Executors

/** Streams the phone camera to the PC as JPEG frames while the PC has the camera switched on. */
class CameraStreamer(private val activity: AppCompatActivity) {
    private val executor: ExecutorService = Executors.newSingleThreadExecutor { Thread(it, "monitorx-camera") }
    private var provider: ProcessCameraProvider? = null
    private var lastSentAt = 0L

    /** Applies the PC's camera settings (start, change or stop). Call on the main thread. */
    fun apply(control: CameraControl) {
        if (!control.on) { stop(); return }

        val future = ProcessCameraProvider.getInstance(activity)
        future.addListener({
            try {
                val p = future.get()
                provider = p
                p.unbindAll()

                val analysis = ImageAnalysis.Builder()
                    .setResolutionSelector(
                        ResolutionSelector.Builder()
                            .setResolutionStrategy(
                                ResolutionStrategy(Size(control.width, control.height),
                                    ResolutionStrategy.FALLBACK_RULE_CLOSEST_HIGHER_THEN_LOWER))
                            .build())
                    .setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
                    .build()
                analysis.setAnalyzer(executor) { image -> analyze(image, control) }

                val selector = if (control.facing == "front") CameraSelector.DEFAULT_FRONT_CAMERA
                else CameraSelector.DEFAULT_BACK_CAMERA
                p.bindToLifecycle(activity, selector, analysis)
            } catch (_: Exception) {
                // no such camera, or camera busy – the PC simply sees no frames
            }
        }, ContextCompat.getMainExecutor(activity))
    }

    private fun analyze(image: ImageProxy, control: CameraControl) {
        try {
            val now = SystemClock.elapsedRealtime()
            if (now - lastSentAt < 1000L / control.fps.coerceAtLeast(1)) return
            lastSentAt = now

            val nv21 = YuvConverter.toNv21(image)
            val yuv = YuvImage(nv21, ImageFormat.NV21, image.width, image.height, null)
            val out = ByteArrayOutputStream(64 * 1024)
            yuv.compressToJpeg(Rect(0, 0, image.width, image.height), control.quality.coerceIn(10, 100), out)
            Link.sendCameraFrame((image.imageInfo.rotationDegrees / 90) and 3, out.toByteArray())
        } catch (_: Exception) {
            // skip a bad frame
        } finally {
            image.close()
        }
    }

    fun stop() {
        try { provider?.unbindAll() } catch (_: Exception) {}
    }

    fun release() {
        stop()
        executor.shutdown()
    }
}
