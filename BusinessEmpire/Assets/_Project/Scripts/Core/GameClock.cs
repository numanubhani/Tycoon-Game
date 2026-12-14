using System;
using BusinessEmpire.Economy;
using UnityEngine;

namespace BusinessEmpire.Core
{
    /// <summary>
    /// In-game clock and store hours. Each day starts at 08:00 (preparation time).
    /// The store opens when the player presses "Open the store" (from 09:00 the clock waits
    /// for that), and closes at 21:00. Once the last customers have left, the day ends:
    /// running costs are charged, the report is filed and the day summary is shown.
    /// </summary>
    public class GameClock : MonoBehaviour
    {
        [Tooltip("In-game minutes per real second (1 = a 12-hour shop day takes 12 real minutes).")]
        [SerializeField] float gameMinutesPerSecond = 1f;
        [SerializeField] int dayStartMinute = 7 * 60 + 30;   // 07:30 (wake up at home)
        [SerializeField] int openingMinute = 9 * 60;    // 09:00
        [SerializeField] int closingMinute = 21 * 60;   // 21:00
        [Tooltip("Customers still inside at closing get this long to finish before the day ends.")]
        [SerializeField] int lastCallMinutes = 30;

        float minuteOfDay;
        bool dayEnded;

        public int Day { get; private set; } = 1;
        public float MinuteOfDay => minuteOfDay;
        public bool IsStoreOpen { get; private set; }
        public bool HasOpenedToday { get; private set; }
        public bool IsDayOver => dayEnded;
        public int OpeningMinute => openingMinute;
        public int ClosingMinute => closingMinute;

        /// <summary>The player may open the store now (it's daytime and it isn't open yet).</summary>
        public bool CanOpen => !IsStoreOpen && !HasOpenedToday && !dayEnded && minuteOfDay >= openingMinute - 0.01f && minuteOfDay < closingMinute; // opens 09:00; closing is final for the day

        /// <summary>Raised when the store opens / closes.</summary>
        public event Action StoreOpened, StoreClosed;

        /// <summary>Raised when the day is over (after last call). The summary screen listens.</summary>
        public event Action DayFinished;

        /// <summary>Raised when a new morning starts (after sleeping).</summary>
        public event Action NewDayStarted;

        /// <summary>A function that says whether customers are still in the store (set by the spawner).</summary>
        public Func<bool> CustomersInside;

        void Awake() => minuteOfDay = dayStartMinute;

        void Update()
        {
            if (dayEnded) return;

            // Before opening, time stops at opening time until the player opens the store.
            float next = minuteOfDay + Time.deltaTime * gameMinutesPerSecond;
            if (!HasOpenedToday && next >= openingMinute) next = openingMinute;
            minuteOfDay = next;

            if (IsStoreOpen && minuteOfDay >= closingMinute) CloseStore();

            if (HasOpenedToday && !IsStoreOpen)
            {
                bool someoneInside = CustomersInside != null && CustomersInside();
                if (!someoneInside || minuteOfDay >= closingMinute + lastCallMinutes) FinishDay();
            }
        }

        public void OpenStore()
        {
            if (!CanOpen) return;
            IsStoreOpen = true;
            HasOpenedToday = true;
            StoreOpened?.Invoke();
        }

        /// <summary>Moves time forward (fast travel). Before opening, time still stops at opening time.</summary>
        public void AdvanceMinutes(float minutes)
        {
            if (dayEnded || minutes <= 0f) return;
            float next = minuteOfDay + minutes;
            if (!HasOpenedToday && next >= openingMinute) next = Mathf.Max(minuteOfDay, openingMinute);
            minuteOfDay = next;
        }

        /// <summary>Closes the store (automatically at closing time, or early by the player).</summary>
        public void CloseStore()
        {
            if (!IsStoreOpen) return;
            IsStoreOpen = false;
            StoreClosed?.Invoke();
        }

        void FinishDay()
        {
            dayEnded = true;
            DayFinished?.Invoke();
        }

        /// <summary>Sleep: start the next morning at 08:00.</summary>
        public void StartNextDay()
        {
            Day++;
            ResetToMorning();
            NewDayStarted?.Invoke();
        }

        /// <summary>Used by New Game and by loading a save (saves are made in the morning).</summary>
        public void SetDay(int day)
        {
            Day = Mathf.Max(1, day);
            ResetToMorning();
        }

        /// <summary>Restores the exact time of a save.</summary>
        public void Restore(int day, float minute, bool hasOpened, bool isOpen)
        {
            Day = Mathf.Max(1, day);
            minuteOfDay = minute;
            HasOpenedToday = hasOpened;
            IsStoreOpen = isOpen;
            dayEnded = false;
        }

        void ResetToMorning()
        {
            minuteOfDay = dayStartMinute;
            IsStoreOpen = false;
            HasOpenedToday = false;
            dayEnded = false;
        }

        /// <summary>"14:05"</summary>
        public string TimeText
        {
            get
            {
                int m = Mathf.FloorToInt(minuteOfDay);
                return $"{m / 60 % 24:00}:{m % 60:00}";
            }
        }

        /// <summary>
        /// Customer traffic for the current time: quiet mornings, a lunch rush (11-14)
        /// and an evening rush (17-20).
        /// </summary>
        public float TrafficMultiplier
        {
            get
            {
                float h = minuteOfDay / 60f;
                if (h < 11f) return 0.7f;
                if (h < 14f) return 1.4f;
                if (h < 17f) return 0.9f;
                if (h < 20f) return 1.5f;
                return 0.7f;
            }
        }

        /// <summary>0 at midnight, 0.5 at noon - used by the sun.</summary>
        public float DayFraction => minuteOfDay / (24f * 60f);
    }
}
