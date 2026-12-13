using BusinessEmpire.Core;
using BusinessEmpire.Player;
using UnityEngine;

namespace BusinessEmpire.World
{
    /// <summary>The bed at home: after the store has closed for the day, sleep to start tomorrow.</summary>
    public class Bed : Interactable
    {
        GameClock clock;
        DayFlowController flow;

        void Start()
        {
            clock = FindAnyObjectByType<GameClock>();
            flow = FindAnyObjectByType<DayFlowController>();
        }

        public override string Prompt => "Sleep";

        public override bool CanInteract(PlayerInteractor who) => base.CanInteract(who) && clock != null && clock.IsDayOver;

        public override void Interact(PlayerInteractor who)
        {
            if (flow != null) flow.Sleep();
        }
    }
}
