using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace BusinessEmpire.UI
{
    /// <summary>HUD icons from Resources/UI/Icons (made by ArtSource/generate_ui_icons.py).</summary>
    [AutoStaticsCleanup]
    public static partial class UiIcons
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string name)
        {
            if (cache.TryGetValue(name, out var s) && s != null) return s;
            s = Resources.Load<Sprite>("UI/Icons/" + name);
            cache[name] = s;
            return s;
        }

        public static Sprite Coin => Get("Coin");
        public static Sprite Calendar => Get("Calendar");
        public static Sprite Cart => Get("Cart");
        /// <summary>White rounded rectangle, 9-sliced: tint it for panels and pills.</summary>
        public static Sprite Rounded => Get("Rounded");
    }
}
