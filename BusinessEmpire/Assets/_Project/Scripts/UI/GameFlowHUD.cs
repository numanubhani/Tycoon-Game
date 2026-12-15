using System.Text;
using BusinessEmpire.Core;
using BusinessEmpire.Economy;
using BusinessEmpire.Missions;
using BusinessEmpire.World;
using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// Day-loop HUD: clock + store status, the guide / mission panel, the "Open the store"
    /// button, the end-of-day summary with Sleep, and the Continue / New Game start menu.
    /// </summary>
    public class GameFlowHUD : MonoBehaviour
    {
        [Header("Always on")]
        [SerializeField] Text clockText;
        [SerializeField] Text missionTitle;
        [SerializeField] Text missionBody;
        [SerializeField] Button openButton;

        [Header("Day summary")]
        [SerializeField] GameObject summaryPanel;
        [SerializeField] Text summaryText;
        [SerializeField] Button sleepButton;

        [Header("Start menu")]
        [SerializeField] GameObject startMenu;
        [SerializeField] Button continueButton;
        [SerializeField] Text continueLabel;
        [SerializeField] Button newGameButton;
        [SerializeField] Text newGameLabel;

        GameClock clock;
        GuideManager guide;
        MissionManager missions;
        DayFlowController flow;
        TravelService travel;
        Button driveHomeButton;
        bool confirmNewGame;
        bool hasSave;
        float refreshTimer;

        void Awake()
        {
            clock = FindAnyObjectByType<GameClock>();
            guide = FindAnyObjectByType<GuideManager>();
            missions = FindAnyObjectByType<MissionManager>();
            flow = FindAnyObjectByType<DayFlowController>();
            travel = FindAnyObjectByType<TravelService>();

            openButton.onClick.AddListener(() => clock?.OpenStore());
            sleepButton.onClick.AddListener(() => flow?.SleepAtHome());
            SetupSummaryButtons();
            continueButton.onClick.AddListener(() => flow?.Continue());
            newGameButton.onClick.AddListener(OnNewGame);
            summaryPanel.SetActive(false);
        }

        void Update()
        {
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.25f;
            RefreshClock();
            RefreshMissions();
        }

        void RefreshClock()
        {
            if (clock == null) return;
            string status = clock.IsStoreOpen ? "<color=#7CFC7C>OPEN</color>"
                          : clock.HasOpenedToday ? "<color=#FF9A6A>CLOSED - last customers</color>"
                          : "<color=#FFD27A>CLOSED</color>";
            clockText.text = $"Day {clock.Day}   {clock.TimeText}   {status}";

            bool guideAllowsOpening = guide == null || guide.Step >= GuideStep.OpenStore;
            bool atStore = travel == null || !travel.HasPoint(TravelDestination.GroceryStore) || travel.IsPlayerAt(TravelDestination.GroceryStore);
            openButton.gameObject.SetActive(clock.CanOpen && guideAllowsOpening && atStore && !summaryPanel.activeSelf && !startMenu.activeSelf);
        }

        void RefreshMissions()
        {
            if (clock != null && clock.IsDayOver && !summaryPanel.activeSelf)
            {
                missionTitle.text = "Day over - time to go home";
                missionBody.text = "Drive home and sleep in your bed to start tomorrow.\nIn a hurry? Phone > Map > Home.";
                return;
            }
            if (clock != null && !clock.HasOpenedToday && travel != null && travel.HasPoint(TravelDestination.GroceryStore)
                && !travel.IsPlayerAt(TravelDestination.GroceryStore) && (guide == null || guide.IsDone))
            {
                missionTitle.text = $"Good morning - Day {clock.Day}";
                missionBody.text = $"Drive to your store and open it ({travel.DistanceTo(TravelDestination.GroceryStore):0} m away).\n" +
                                   (travel.HasVisited(TravelDestination.GroceryStore) ? "Or use Phone > Map to fast travel." : "Walk up to your car and press Drive.");
                return;
            }
            if (guide != null && !guide.IsDone)
            {
                missionTitle.text = $"First day  {(int)guide.Step + 1}/{(int)GuideStep.Done}:  {guide.Title}";
                missionBody.text = guide.Hint;
                return;
            }
            missionTitle.text = "Today's missions";
            if (missions == null || missions.Missions.Count == 0)
            {
                missionBody.text = guide != null && guide.IsDone && clock != null && clock.Day == 1
                    ? "Great first day! Daily missions start tomorrow."
                    : "No missions today.";
                return;
            }
            var sb = new StringBuilder();
            foreach (var m in missions.Missions)
            {
                string colour = m.Completed ? "#7CFC7C" : m.Failed ? "#FF8080" : "#FFFFFF";
                sb.Append($"<color={colour}>- {MissionManager.Describe(m)}</color>\n");
            }
            missionBody.text = sb.ToString();
        }

        // ---------------- day summary ----------------

        public void ShowDaySummary(DailyReport r, MissionManager dayMissions)
        {
            var sb = new StringBuilder();
            sb.Append($"<size=44><b>Day {r.Day} closed</b></size>\n\n");
            sb.Append($"Customers served   {r.SalesCount}      Missed sales   {r.MissedSales}\n");
            sb.Append($"Revenue   {Money.Format(r.RevenueCents)}   (cash {Money.Format(r.CashCents)} · card {Money.Format(r.CardCents)} · NFC {Money.Format(r.NfcCents)})\n");
            sb.Append($"Cost of goods   -{Money.Format(r.CostOfGoodsCents)}\n");
            sb.Append($"Gross profit   {Money.Format(r.GrossProfitCents)}\n");
            if (r.OtherIncomeCents > 0) sb.Append($"Mission rewards   +{Money.Format(r.OtherIncomeCents)}\n");
            sb.Append($"Rent -{Money.Format(r.RentCents)}   Electricity -{Money.Format(r.ElectricityCents)}   Salaries -{Money.Format(r.SalariesCents)}");
            if (r.HiringFeesCents > 0) sb.Append($"   Hiring fees -{Money.Format(r.HiringFeesCents)}");
            sb.Append('\n');
            if (r.Thefts > 0 || r.ThievesCaught > 0)
                sb.Append($"Shoplifting   <color=#FF8080>-{Money.Format(r.TheftLossCents)}</color> ({r.Thefts} got away, {r.ThievesCaught} caught)\n");
            if (r.TillWaitCount > 0) sb.Append($"Average wait at the till   {r.AverageTillWaitSeconds:0} s\n");
            if (r.SuppliedToRestaurantCents > 0) sb.Append($"Supplies sold to your restaurant   {Money.Format(r.SuppliedToRestaurantCents)} (profit {Money.Format(r.SuppliedToRestaurantCents - r.SuppliedCostCents)})\n");
            string colour = r.NetProfitCents >= 0 ? "#7CFC7C" : "#FF8080";
            sb.Append($"\n<size=40><b>Net profit   <color={colour}>{Money.Format(r.NetProfitCents)}</color></b></size>\n");
            sb.Append($"Stock bought today   {Money.Format(r.StockPurchasesCents)}\n");
            sb.Append($"Balance   <b>{Money.Format(r.ClosingBalanceCents)}</b>\n");

            var restaurant = FindAnyObjectByType<BusinessEmpire.Restaurants.RestaurantBusiness>();
            var rd = restaurant != null && restaurant.Owned && restaurant.Ledger != null ? restaurant.Ledger.LastDay : null;
            if (rd != null && rd.Day == r.Day)
            {
                string rc = rd.NetProfitCents >= 0 ? "#7CFC7C" : "#FF8080";
                sb.Append($"\n<b>{restaurant.DisplayName}</b>   {rd.Diners} guests ({rd.LeftUnhappy} left unhappy)   revenue {Money.Format(rd.RevenueCents)}   net <color={rc}>{Money.Format(rd.NetProfitCents)}</color>\n");
                long empire = r.NetProfitCents + rd.NetProfitCents;
                sb.Append($"<b>Empire net profit   <color={(empire >= 0 ? "#7CFC7C" : "#FF8080")}>{Money.Format(empire)}</color></b>\n");
            }

            if (dayMissions != null && dayMissions.Missions.Count > 0)
            {
                sb.Append("\n<b>Missions</b>\n");
                foreach (var m in dayMissions.Missions)
                    sb.Append(m.Completed ? $"<color=#7CFC7C>Done</color>  {m.Title}  +{Money.Format(m.RewardCents)}\n" : $"<color=#FF8080>Missed</color>  {m.Title}\n");
            }
            summaryText.text = sb.ToString();
            summaryPanel.SetActive(true);
        }

        public void HideDaySummary() => summaryPanel.SetActive(false);

        /// <summary>Two choices under the day summary: sleep now (fast travel home) or drive home yourself.</summary>
        void SetupSummaryButtons()
        {
            if (summaryText != null) summaryText.fontSize = 27; // room for the restaurant lines (M9)
            var sleepRect = (RectTransform)sleepButton.transform;
            sleepRect.sizeDelta = new Vector2(500f, 100f);
            sleepRect.anchoredPosition = new Vector2(-265f, 80f);
            var sleepLabel = sleepButton.GetComponentInChildren<Text>();
            if (sleepLabel != null) sleepLabel.text = "Go home & sleep";

            driveHomeButton = Instantiate(sleepButton, sleepButton.transform.parent);
            driveHomeButton.name = "DriveHomeButton";
            driveHomeButton.onClick.RemoveAllListeners();
            driveHomeButton.onClick.AddListener(() => flow?.DriveHomeYourself());
            var driveRect = (RectTransform)driveHomeButton.transform;
            driveRect.anchoredPosition = new Vector2(265f, 80f);
            driveHomeButton.image.color = new Color(0.25f, 0.7f, 0.35f);
            var driveLabel = driveHomeButton.GetComponentInChildren<Text>();
            if (driveLabel != null) driveLabel.text = "Drive home myself";
        }

        // ---------------- start menu ----------------

        public void ShowStartMenu(bool saveExists, int savedDay)
        {
            hasSave = saveExists;
            confirmNewGame = false;
            continueButton.gameObject.SetActive(saveExists);
            continueLabel.text = $"Continue  (Day {savedDay})";
            newGameLabel.text = "New Game";
            startMenu.SetActive(true);
        }

        public void HideStartMenu() => startMenu.SetActive(false);

        void OnNewGame()
        {
            if (hasSave && !confirmNewGame)
            {
                confirmNewGame = true;
                newGameLabel.text = "Tap again: erase save and start over";
                return;
            }
            flow?.NewGame();
        }
    }
}
