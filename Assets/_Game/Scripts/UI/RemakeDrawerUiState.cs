using System;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Encapsulated, resettable UI state container for RemakeDrawerViews & transient feed signatures.
    /// Prevents leaked selection/draft/cache state across character slot switches, logouts, and domain reloads.
    /// </summary>
    public sealed class RemakeDrawerUiState
    {
        public static RemakeDrawerUiState Current { get; private set; } = new RemakeDrawerUiState();

        // Feed signature caches (prevent ScrollView wipe + scroll-jerk on unchanged background polls)
        public string LastDmFriendId = "";
        public int LastDmCount = -1;
        public string LastDmLastId = "";
        public long LastDmLastTs = -1;
        public bool LastDmLightTheme;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Current = new RemakeDrawerUiState();
            RemakeDrawerViews.ResetUiStateForProfileSwitch();
        }

        public void Reset()
        {
            LastDmFriendId = "";
            LastDmCount = -1;
            LastDmLastId = "";
            LastDmLastTs = -1;
            LastDmLightTheme = false;
        }
    }
}
