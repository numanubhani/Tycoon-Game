using System.Text;
using BusinessEmpire.Business;
using BusinessEmpire.Economy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// Till screen shown while the player stands at the cashier point.
    /// One big context button does the next step: scan item, then take the payment
    /// (give change for cash, request card payment, or wait for the phone tap).
    /// Keyboard: Space = main button (for testing in the editor).
    /// </summary>
    public class CheckoutPanelUI : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] Text headerText;
        [SerializeField] Text itemsText;
        [SerializeField] Text totalText;
        [SerializeField] Text paymentText;
        [SerializeField] Button primaryButton;
        [SerializeField] Text primaryButtonLabel;
        [SerializeField] GameObject waitingBanner;
        [SerializeField] Text waitingBannerText;

        CheckoutCounter counter;
        Text amountsText;   // right-aligned price column next to itemsText (built in code)

        void Start()
        {
            counter = FindAnyObjectByType<CheckoutCounter>();
            if (itemsText != null)
            {
                amountsText = Instantiate(itemsText, itemsText.transform.parent);
                amountsText.name = "Amounts";
                amountsText.alignment = TextAnchor.UpperRight;
                amountsText.horizontalOverflow = HorizontalWrapMode.Overflow;
                itemsText.horizontalOverflow = HorizontalWrapMode.Overflow;
                itemsText.supportRichText = amountsText.supportRichText = true;
            }
            if (primaryButton != null) primaryButton.onClick.AddListener(OnPrimary);
            Refresh();
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) OnPrimary();
            Refresh(); // cheap: a few text assignments
        }

        void OnPrimary()
        {
            if (counter != null) counter.PrimaryAction();
        }

        void Refresh()
        {
            if (counter == null)
            {
                panel.SetActive(false);
                waitingBanner.SetActive(false);
                return;
            }

            bool atTill = counter.IsPlayerAtTill;
            bool staffed = counter.IsCashierPresent;
            var session = counter.Session;

            // Banner: customers are waiting but nobody is at the till
            bool someoneWaiting = counter.WaitingCount > 0;
            waitingBanner.SetActive(someoneWaiting && !staffed);
            if (someoneWaiting && !staffed)
                waitingBannerText.text = counter.WaitingCount == 1 ? "Grocery store: a customer is waiting at the checkout" : $"Grocery store: {counter.WaitingCount} customers waiting at the checkout";

            panel.SetActive(atTill);
            if (!atTill) return;

            if (session == null)
            {
                headerText.text = "Checkout";
                itemsText.text = counter.WaitingCount > 0 ? "Customer walking to the till..." : "No customers yet.";
                if (amountsText != null) amountsText.text = string.Empty;
                totalText.text = string.Empty;
                paymentText.text = string.Empty;
                primaryButton.gameObject.SetActive(false);
                return;
            }

            headerText.text = $"{session.Customer.CustomerName}  ·  {session.ItemCount} items";
            BillFormatter.Columns(session, 9, out string names, out string amounts);
            itemsText.text = names;
            if (amountsText != null) amountsText.text = amounts;
            totalText.text = $"Total  {Money.Format(session.ScannedTotalCents)}";
            paymentText.text = BuildPaymentLine(session);

            string label = counter.PrimaryActionLabel;
            primaryButton.gameObject.SetActive(label != null);
            primaryButton.interactable = counter.CanUsePrimaryAction;
            if (label != null) primaryButtonLabel.text = label;
        }

        static string BuildPaymentLine(CheckoutSession session)
        {
            if (session.Stage == CheckoutStage.Scanning) return $"Will pay by: {session.Method.DisplayName()}";
            if (session.Method == PaymentMethod.Cash)
                return $"Cash given {Money.Format(session.CashGivenCents)}   ·   Change {Money.Format(session.ChangeDueCents)}";
            return session.Method == PaymentMethod.Card ? "Customer pays by card" : "Customer pays with phone (NFC)";
        }
    }
}
