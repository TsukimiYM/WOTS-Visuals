// Release builds omit all diagnostic calls, including evaluation of their arguments.
namespace WotsOcean {
    partial class OceanPlugin {
        [System.Diagnostics.Conditional("WOTS_DEVELOPER_LOG")]
        void LogInfo(object value) {
#if WOTS_DEVELOPER_LOG
            Logger.LogInfo(value);
#endif
        }
        [System.Diagnostics.Conditional("WOTS_DEVELOPER_LOG")]
        void LogWarning(object value) {
#if WOTS_DEVELOPER_LOG
            Logger.LogWarning(value);
#endif
        }
        [System.Diagnostics.Conditional("WOTS_DEVELOPER_LOG")]
        void LogError(object value) {
#if WOTS_DEVELOPER_LOG
            Logger.LogError(value);
#endif
        }
    }
}
