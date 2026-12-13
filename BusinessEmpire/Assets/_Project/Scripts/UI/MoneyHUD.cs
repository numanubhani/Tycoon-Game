using BusinessEmpire.Economy;
using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.UI
{
    /// <summary>Top-of-screen readout of the store's balance and today's takings.</summary>
    public class MoneyHUD : MonoBehaviour
    {
        [SerializeField] Text label;

        BusinessAccount account;

        void Start()
        {
            account = FindAnyObjectByType<BusinessAccount>();
            if (account != null) account.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (account != null) account.Changed -= Refresh;
        }

        void Refresh()
        {
            if (label == null) return;
            label.text = account == null
                ? string.Empty
                : $"Store  {Money.Format(account.BalanceCents)}     Today  {Money.Format(account.TodayRevenueCents)}  ({account.TodaySalesCount} sales)";
        }
    }
}
