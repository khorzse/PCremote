package hu.pcremote.ui

fun interface AirMouseTuning {
    fun onSample(tNs: Long, wx: Float, wz: Float)
}
