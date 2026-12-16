using System.Collections.Generic;
using System.Text;
using BusinessEmpire.Economy;
using BusinessEmpire.Inventory;

namespace BusinessEmpire.Business
{
    /// <summary>
    /// Turns a checkout session into bill lines: every scanned product with quantity and price,
    /// grouped ("Milk x2  $3.20"), plus the total. Used by the till screen and the checkout panel.
    /// </summary>
    public static class BillFormatter
    {
        public struct Line
        {
            public ProductDefinition Product;
            public int Quantity;
            public long UnitCents;
            public long TotalCents;
        }

        /// <summary>Scanned items grouped by product + price, in the order they were first scanned.</summary>
        public static List<Line> Lines(CheckoutSession session)
        {
            var lines = new List<Line>();
            if (session == null) return lines;
            for (int i = 0; i < session.ScannedCount; i++)
            {
                var p = session.Items[i];
                long price = session.ScannedPrices[i];
                int found = -1;
                for (int k = 0; k < lines.Count; k++)
                    if (lines[k].Product == p && lines[k].UnitCents == price) { found = k; break; }
                if (found >= 0)
                {
                    var l = lines[found];
                    l.Quantity++;
                    l.TotalCents += price;
                    lines[found] = l;
                }
                else lines.Add(new Line { Product = p, Quantity = 1, UnitCents = price, TotalCents = price });
            }
            return lines;
        }

        /// <summary>
        /// Two text columns that line up: names (left aligned) and amounts (right aligned).
        /// Shows the newest lines if there are more than <paramref name="maxLines"/>.
        /// </summary>
        public static void Columns(CheckoutSession session, int maxLines, out string names, out string amounts)
        {
            var lines = Lines(session);
            var n = new StringBuilder();
            var a = new StringBuilder();
            int start = UnityEngine.Mathf.Max(0, lines.Count - maxLines);
            if (start > 0)
            {
                n.Append($"<color=#9AA6B8>... {start} more line(s) above</color>\n");
                a.Append('\n');
            }
            for (int i = start; i < lines.Count; i++)
            {
                var l = lines[i];
                n.Append(l.Product.DisplayName);
                if (l.Quantity > 1) n.Append($"  <color=#9AA6B8>x{l.Quantity} @ {Money.Format(l.UnitCents)}</color>");
                n.Append('\n');
                a.Append(Money.Format(l.TotalCents)).Append('\n');
            }
            int remaining = session != null ? session.ItemCount - session.ScannedCount : 0;
            if (remaining > 0) n.Append($"<color=#FFD27A>{remaining} item(s) still to scan</color>");
            names = n.ToString();
            amounts = a.ToString();
        }

        public static int ScannedItems(CheckoutSession s) => s != null ? s.ScannedCount : 0;
    }
}
