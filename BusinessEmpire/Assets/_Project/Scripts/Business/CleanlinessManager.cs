using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace BusinessEmpire.Business
{
    /// <summary>
    /// Tracks mess in the store. Shoppers occasionally leave a spill; each spill makes the
    /// store less clean, and a dirty store attracts fewer customers.
    /// </summary>
    public class CleanlinessManager : MonoBehaviour
    {
        [SerializeField] DirtSpot dirtPrefab;
        [SerializeField] int maxSpots = 12;

        readonly List<DirtSpot> spots = new List<DirtSpot>();

        public IReadOnlyList<DirtSpot> Spots => spots;

        /// <summary>1 = spotless, 0 = filthy (10% less per spill).</summary>
        public float Cleanliness => Mathf.Clamp01(1f - spots.Count * 0.1f);

        /// <summary>Customers arrive this much slower: +15% time between customers per spill.</summary>
        public float SpawnIntervalMultiplier => 1f + spots.Count * 0.15f;

        public event Action Changed;

        /// <summary>Maybe leaves a spill near a position (used by customers).</summary>
        public void TrySpawnDirt(Vector3 near, float chance)
        {
            if (dirtPrefab == null || spots.Count >= maxSpots || UnityEngine.Random.value > chance) return;
            Vector3 p = near + new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), 0f, UnityEngine.Random.Range(-0.6f, 0.6f));
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1f, NavMesh.AllAreas)) return;

            var spot = Instantiate(dirtPrefab, hit.position, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), transform);
            spot.name = "DirtSpot";
            spot.Init(this);
            spots.Add(spot);
            Changed?.Invoke();
        }

        /// <summary>Removes every spill (new game / before loading a save).</summary>
        public void ClearAll()
        {
            foreach (var s in spots) if (s != null) Destroy(s.gameObject);
            spots.Clear();
            Changed?.Invoke();
        }

        /// <summary>Puts a spill exactly here (loading a save).</summary>
        public void SpawnAt(Vector3 position)
        {
            if (dirtPrefab == null) return;
            var spot = Instantiate(dirtPrefab, position, Quaternion.identity, transform);
            spot.name = "DirtSpot";
            spot.Init(this);
            spots.Add(spot);
            Changed?.Invoke();
        }

        public void Remove(DirtSpot spot)
        {
            if (spots.Remove(spot)) Changed?.Invoke();
        }

        public DirtSpot ClosestFreeSpot(Vector3 from)
        {
            DirtSpot best = null;
            float bestDistance = float.MaxValue;
            foreach (var s in spots)
            {
                if (s == null || s.ReservedBy != null) continue;
                float d = (s.transform.position - from).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = s; }
            }
            return best;
        }
    }
}
