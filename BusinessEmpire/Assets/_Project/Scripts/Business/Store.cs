using UnityEngine;

namespace BusinessEmpire.Business
{
    /// <summary>
    /// Root component of one business location. Gives quick access to its sections,
    /// checkouts and points. Finances, staff and opening hours hook in here later (M4-M6).
    /// </summary>
    public class Store : MonoBehaviour
    {
        [SerializeField] string storeName = "Corner Grocery";

        public string StoreName => storeName;
        public ShelfSection[] Sections => GetComponentsInChildren<ShelfSection>();
        public CheckoutCounter[] Checkouts => GetComponentsInChildren<CheckoutCounter>();
        public StorePoint[] Points => GetComponentsInChildren<StorePoint>();
    }
}
