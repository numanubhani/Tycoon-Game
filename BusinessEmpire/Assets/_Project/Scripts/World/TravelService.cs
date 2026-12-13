using System;
using System.Collections.Generic;
using BusinessEmpire.Core;
using BusinessEmpire.Player;
using BusinessEmpire.Vehicles;
using UnityEngine;

namespace BusinessEmpire.World
{
    /// <summary>
    /// Knows where home and the store are, where the player is, and handles fast travel:
    /// once you have been somewhere (walked or driven), Phone > Map can take you there.
    /// Fast travel brings your car along and costs a little game time.
    /// </summary>
    public class TravelService : MonoBehaviour
    {
        [SerializeField] float fastTravelMinutes = 10f;

        readonly HashSet<TravelDestination> visited = new HashSet<TravelDestination>();
        readonly Dictionary<TravelDestination, TravelPoint> points = new Dictionary<TravelDestination, TravelPoint>();
        PlayerMotor player;
        CarController car;
        GameClock clock;
        float checkTimer;

        public event Action Changed;

        public float FastTravelMinutes => fastTravelMinutes;
        public CarController Car => car;
        public IEnumerable<TravelDestination> Visited => visited;

        void Awake()
        {
            foreach (var p in FindObjectsByType<TravelPoint>()) points[p.Destination] = p;
            player = FindAnyObjectByType<PlayerMotor>();
            car = FindAnyObjectByType<CarController>();
            clock = FindAnyObjectByType<GameClock>();
        }

        void Update()
        {
            checkTimer -= Time.deltaTime;
            if (checkTimer > 0f) return;
            checkTimer = 0.5f;
            foreach (var kv in points)
                if (!visited.Contains(kv.Key) && kv.Value.Contains(PlayerPosition))
                {
                    visited.Add(kv.Key);
                    Changed?.Invoke();
                }
        }

        // ---------------- queries ----------------

        public TravelPoint Point(TravelDestination d) => points.TryGetValue(d, out var p) ? p : null;
        public bool HasPoint(TravelDestination d) => points.ContainsKey(d);
        public bool HasVisited(TravelDestination d) => visited.Contains(d);
        public bool IsDriving => CarController.Driven != null;

        /// <summary>Where the player is (the car's position while driving).</summary>
        public Vector3 PlayerPosition =>
            CarController.Driven != null ? CarController.Driven.transform.position :
            player != null ? player.transform.position : Vector3.zero;

        public bool IsPlayerAt(TravelDestination d)
        {
            var p = Point(d);
            return p == null || p.Contains(PlayerPosition);
        }

        public float DistanceTo(TravelDestination d)
        {
            var p = Point(d);
            if (p == null) return 0f;
            Vector3 a = PlayerPosition, b = p.transform.position;
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        public bool CanFastTravel(TravelDestination d, out string reason)
        {
            reason = string.Empty;
            if (Point(d) == null) { reason = "Not on the map."; return false; }
            if (!HasVisited(d)) { reason = "Drive there once to unlock fast travel."; return false; }
            if (IsPlayerAt(d)) { reason = "You are here."; return false; }
            return true;
        }

        // ---------------- moving the player ----------------

        /// <summary>Fast travel: you and your car arrive at the destination after a short trip.</summary>
        public bool FastTravel(TravelDestination d)
        {
            if (!CanFastTravel(d, out _)) return false;
            MoveTo(d, wake: false, bringCar: true);
            if (clock != null) clock.AdvanceMinutes(fastTravelMinutes);
            return true;
        }

        /// <summary>Puts the player (and optionally the car) at a destination without time passing.</summary>
        public void MoveTo(TravelDestination d, bool wake, bool bringCar)
        {
            var p = Point(d);
            if (p == null) return;
            Transform spot = wake ? p.WakeSpot : p.ArriveSpot;

            var driven = CarController.Driven;
            if (driven != null) driven.ExitTo(spot.position, spot.rotation);
            else PlacePlayer(spot.position, spot.rotation);

            if (bringCar && car != null && p.CarSpot != null) car.Teleport(p.CarSpot.position, p.CarSpot.rotation);
            visited.Add(d);
            Changed?.Invoke();
        }

        public void PlacePlayer(Vector3 position, Quaternion rotation)
        {
            if (player == null) return;
            var carry = player.GetComponent<PlayerCarry>();
            if (carry != null && carry.IsCarrying) carry.Drop();
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
        }

        // ---------------- save / new game ----------------

        public void ResetVisited(params TravelDestination[] known)
        {
            visited.Clear();
            foreach (var d in known) visited.Add(d);
            Changed?.Invoke();
        }

        public void RestoreVisited(IEnumerable<int> saved)
        {
            visited.Clear();
            if (saved != null) foreach (int d in saved) visited.Add((TravelDestination)d);
            Changed?.Invoke();
        }
    }
}
