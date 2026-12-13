namespace B3AMod
{
    /// <summary>Retry missing assets without per-frame disk checks or identical log messages.</summary>
    internal sealed class AssetLoadRetry
    {
        float nextAttempt;
        string lastFailure;
        internal bool Begin(float now)
        {
            if (now < nextAttempt)
                return false;
            nextAttempt = now + 5f;
            return true;
        }

        internal void Failed(string message)
        {
            if (message == lastFailure)
                return;
            lastFailure = message;
            ModLog.Info(message + " (retry every 5s; identical failures suppressed)");
        }

        internal void Loaded()
        {
            if (lastFailure != null)
                ModLog.Info("[ASSETRETRY] recovered: " + lastFailure);
            lastFailure = null;
            nextAttempt = 0f;
        }
    }
}
