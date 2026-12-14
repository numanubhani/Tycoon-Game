using System;
using System.Collections.Generic;
using BusinessEmpire.Core;
using UnityEngine;

namespace BusinessEmpire.Alerts
{
    /// <summary>
    /// Collects alerts from the store (sold out, long queue, shoplifter...), shows them as pop-ups
    /// and in Phone > Alerts. Each alert type has a cooldown so the phone never spams the player.
    /// </summary>
    public class AlertCenter : MonoBehaviour
    {
        [SerializeField] int maxAlerts = 40;
        [Tooltip("Default seconds before the same alert (same key) can show again.")]
        [SerializeField] float defaultCooldown = 60f;

        readonly List<Alert> alerts = new List<Alert>();
        readonly Dictionary<string, float> lastPosted = new Dictionary<string, float>();
        GameClock clock;

        /// <summary>Newest first.</summary>
        public IReadOnlyList<Alert> Alerts => alerts;
        public int UnreadCount { get; private set; }

        /// <summary>Raised for every new alert (the pop-up listens to this).</summary>
        public event Action<Alert> Posted;
        public event Action Changed;

        void Awake() => clock = FindAnyObjectByType<GameClock>();

        /// <summary>Posts an alert. key + cooldown stop the same alert repeating; null key = always post.</summary>
        public Alert Post(AlertKind kind, string message, string key = null, float cooldownSeconds = -1f)
        {
            if (key != null)
            {
                float cd = cooldownSeconds >= 0f ? cooldownSeconds : defaultCooldown;
                if (lastPosted.TryGetValue(key, out float t) && Time.time - t < cd) return null;
                lastPosted[key] = Time.time;
            }

            var alert = new Alert
            {
                Kind = kind,
                Message = message,
                Day = clock != null ? clock.Day : 1,
                TimeText = clock != null ? clock.TimeText : string.Empty
            };
            alerts.Insert(0, alert);
            if (alerts.Count > maxAlerts) alerts.RemoveAt(alerts.Count - 1);
            UnreadCount++;
            Posted?.Invoke(alert);
            Changed?.Invoke();
            return alert;
        }

        public void MarkAllRead()
        {
            if (UnreadCount == 0) return;
            foreach (var a in alerts) a.Read = true;
            UnreadCount = 0;
            Changed?.Invoke();
        }

        public void Clear()
        {
            alerts.Clear();
            UnreadCount = 0;
            Changed?.Invoke();
        }

        /// <summary>New game / loading: forget old alerts and cooldowns.</summary>
        public void ResetAll()
        {
            lastPosted.Clear();
            Clear();
        }
    }
}
