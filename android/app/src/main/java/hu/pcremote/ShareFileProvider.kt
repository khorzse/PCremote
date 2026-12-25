package hu.pcremote

import androidx.core.content.FileProvider

/**
 * Külön FileProvider-osztály kell, hogy a release mérési CSV-je és a debug légegér-rögzítés ne ütközzön a manifest
 * összefésülésekor.
 */
class ShareFileProvider : FileProvider()
