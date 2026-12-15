using UnityEngine;

namespace BusinessEmpire.Restaurants
{
    public enum TableState { Free, Occupied, Dirty }

    /// <summary>A table for one guest party: seat, the waiter's spot, food and dirty-plate visuals.</summary>
    public class RestaurantTable : MonoBehaviour
    {
        [SerializeField] Transform seat;
        [SerializeField] Transform waiterSpot;
        [SerializeField] GameObject foodVisual;
        [SerializeField] GameObject dirtyVisual;

        public Transform Seat => seat;
        public Transform WaiterSpot => waiterSpot;
        public TableState State { get; private set; } = TableState.Free;
        public Diner Guest { get; private set; }

        /// <summary>The waiter working on this table right now (stops two waiters doing the same job).</summary>
        public Object ReservedBy { get; set; }

        void Awake() => ShowVisuals(false, false);

        public void SeatGuest(Diner guest)
        {
            Guest = guest;
            State = TableState.Occupied;
        }

        public void ShowFood(bool on) => ShowVisuals(on, false);

        /// <summary>The guest left: dirty plates if they ate, otherwise the table is free again.</summary>
        public void GuestLeft(bool ate)
        {
            Guest = null;
            ReservedBy = null;
            State = ate ? TableState.Dirty : TableState.Free;
            ShowVisuals(false, ate);
        }

        public void Clean()
        {
            if (State == TableState.Dirty) BusinessEmpire.Audio.AudioManager.PlayAt(BusinessEmpire.Audio.Sfx.PlateClink, transform.position + Vector3.up, 0.5f);
            State = TableState.Free;
            ReservedBy = null;
            ShowVisuals(false, false);
        }

        /// <summary>New game / loading.</summary>
        public void ResetTable()
        {
            Guest = null;
            Clean();
        }

        void ShowVisuals(bool food, bool dirty)
        {
            if (foodVisual != null) foodVisual.SetActive(food);
            if (dirtyVisual != null) dirtyVisual.SetActive(dirty);
        }
    }
}
