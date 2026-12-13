using BusinessEmpire.Business;
using BusinessEmpire.Economy;
using UnityEngine;

namespace BusinessEmpire.Employees
{
    /// <summary>
    /// Works the till: stands at the cashier point, scans items and takes cash, card or NFC
    /// payments. Faster with higher efficiency; friendlier with better customer service.
    /// </summary>
    public class CashierWorker : EmployeeWorker
    {
        CheckoutCounter counter;
        bool atPost;
        bool heading;
        float actionTimer;

        protected override void OnHired()
        {
            counter = Store != null ? Store.GetComponentInChildren<CheckoutCounter>() : null;
            Status = "Walking to the till";
        }

        protected override void Work()
        {
            if (counter == null) return;

            if (!atPost)
            {
                if (!heading) { MoveTo(counter.CashierPoint); heading = true; Status = "Walking to the till"; }
                if (Arrived() || FlatDistance(counter.CashierPoint.position) < 0.3f)
                {
                    atPost = true;
                    heading = false;
                    counter.SetStaffCashier(this, true);
                }
                return;
            }

            Face(counter.CashierPoint.forward);
            var session = counter.Session;
            if (session == null || !counter.CanUsePrimaryAction)
            {
                Status = session != null && session.Stage == CheckoutStage.Processing ? "Waiting for the payment" : "At the till";
                return;
            }

            Status = $"Serving {session.Customer.CustomerName}";
            actionTimer -= Time.deltaTime;
            if (actionTimer > 0f) return;

            bool scanning = session.Stage == CheckoutStage.Scanning;
            if (!scanning) SayPaymentLine(session);
            counter.PrimaryAction();
            actionTimer = (scanning ? 1.1f : 1.4f) / Record.SpeedFactor;
        }

        void SayPaymentLine(CheckoutSession session)
        {
            bool friendly = Record.CustomerService >= 3;
            switch (session.Method)
            {
                case PaymentMethod.Cash:
                    Say(session.ChangeDueCents > 0
                        ? $"Your change, {Money.Format(session.ChangeDueCents)}" + (friendly ? ". Have a nice day!" : ".")
                        : friendly ? "Exact money, thank you!" : "Thanks.");
                    break;
                case PaymentMethod.Card:
                    Say(friendly ? "Card please. Thank you!" : "Card.");
                    break;
                default:
                    Say(friendly ? "Just tap your phone. Thanks!" : "Tap here.");
                    break;
            }
        }

        protected override void OnBreakStarted()
        {
            atPost = false;
            heading = false;
            if (counter != null) counter.SetStaffCashier(this, false);
        }

        void OnDestroy()
        {
            if (counter != null) counter.SetStaffCashier(this, false);
        }
    }
}
