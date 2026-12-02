using System.Collections.Generic;
using OC2Haptic.Core;

namespace OC2Haptic.GameEvents
{
    internal static class LocalBindingCandidates
    {
        internal static BindingPadChoice[] Read()
        {
            var actors=new List<PersonalActor>();
            if(!PlayerInputLookup.IsAwake())return new BindingPadChoice[0];
            var providers=PlayerIDProvider.s_AllProviders;
            if(providers!=null)for(int i=0;i<providers.Count;i++)
            {
                var provider=providers._items[i];
                if(provider!=null && provider.IsLocallyControlled())actors.Add(PlayerResolver.ReadPersonalActor(provider));
            }
            return BindingPadCatalog.FromActors(actors);
        }
    }
}
