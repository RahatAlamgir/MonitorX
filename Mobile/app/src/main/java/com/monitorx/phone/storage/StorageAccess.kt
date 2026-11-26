package com.monitorx.phone.storage

import android.Manifest
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Environment
import android.provider.Settings
import androidx.core.content.ContextCompat
import java.io.File

/** Permission check and path safety for phone storage access. */
object StorageAccess {
    val root: File get() = Environment.getExternalStorageDirectory()

    fun hasPermission(context: Context): Boolean =
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) Environment.isExternalStorageManager()
        else ContextCompat.checkSelfPermission(context, Manifest.permission.READ_EXTERNAL_STORAGE) == PackageManager.PERMISSION_GRANTED

    /** Intent that opens the system screen where the user grants "All files access". */
    fun permissionIntent(context: Context): Intent =
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R)
            Intent(Settings.ACTION_MANAGE_APP_ALL_FILES_ACCESS_PERMISSION, Uri.parse("package:${context.packageName}"))
        else Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:${context.packageName}"))

    /** Resolves a path from the PC. "" means the storage root. Returns null if it would leave the storage root. */
    fun resolve(path: String): File? {
        val base = root.canonicalFile
        val file = if (path.isEmpty()) base else File(path).let { if (it.isAbsolute) it else File(base, path) }
        val canonical = try { file.canonicalFile } catch (_: Exception) { return null }
        return if (canonical == base || canonical.path.startsWith(base.path + File.separator)) canonical else null
    }
}
