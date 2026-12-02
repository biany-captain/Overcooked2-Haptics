using System;
using System.Collections.Generic;
using OC2Haptic.Core;

internal static class CatchSourceTests
{
    internal static void Add(Dictionary<string,Action> tests)
    {
        tests.Add("catch source selection is exclusive and only pinned client confirmation wins", delegate
        {
            Check(CatchSourcePolicy.Select(true,true,true)==CatchHookSource.ClientConfirmation);
            Check(CatchSourcePolicy.Select(true,true,false)==CatchHookSource.ClientConfirmation);
            Check(CatchSourcePolicy.Select(false,true,true)==CatchHookSource.ServerFallback);
            Check(CatchSourcePolicy.Select(true,false,true)==CatchHookSource.ServerFallback);
            Check(CatchSourcePolicy.Select(false,true,false)==CatchHookSource.Unavailable);
            Check(CatchSourcePolicy.Select(true,false,false)==CatchHookSource.Unavailable);
        });
    }
    private static void Check(bool value){if(!value)throw new Exception("Catch source exclusivity failed");}
}
