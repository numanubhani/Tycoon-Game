using UnityEngine;

namespace BusinessEmpire.Restaurants
{
    /// <summary>A named spot in the restaurant (placed by the M9 builder).</summary>
    public class RestaurantPoint : MonoBehaviour
    {
        [SerializeField] RestaurantPointType type;
        public RestaurantPointType Type => type;
    }
}
