using BusinessEmpire.Core;
using UnityEngine;

namespace BusinessEmpire.Business
{
    /// <summary>The green neon "OPEN" sign in the shop window: lit only while the store is open.</summary>
    public class OpenSign : MonoBehaviour
    {
        [SerializeField] Renderer neon;
        GameClock clock;
        float timer;

        void Start()
        {
            clock = FindAnyObjectByType<GameClock>();
            if (neon == null) neon = GetComponentInChildren<Renderer>();
            Apply();
        }

        void Update()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = 1f;
            Apply();
        }

        void Apply()
        {
            if (neon != null) neon.enabled = clock != null && clock.IsStoreOpen;
        }

        public void SetRenderer(Renderer r) => neon = r;
    }
}
