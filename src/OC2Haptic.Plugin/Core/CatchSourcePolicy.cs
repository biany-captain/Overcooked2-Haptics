namespace OC2Haptic.Core
{
    public enum CatchHookSource { Unavailable, ClientConfirmation, ServerFallback }
    public static class CatchSourcePolicy
    {
        public static CatchHookSource Select(bool pinnedBuild,bool clientApi,bool serverApi)
        {
            if(pinnedBuild && clientApi)return CatchHookSource.ClientConfirmation;
            return serverApi?CatchHookSource.ServerFallback:CatchHookSource.Unavailable;
        }
    }
}
