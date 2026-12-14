namespace BusinessEmpire.Alerts
{
    /// <summary>One notification on the phone (kept for the current session, not saved).</summary>
    public class Alert
    {
        public AlertKind Kind;
        public string Message;
        public int Day;
        public string TimeText;
        public bool Read;

        /// <summary>Urgent alerts are shown in red (theft, suspicious customers).</summary>
        public bool IsUrgent => Kind == AlertKind.Suspicious || Kind == AlertKind.Theft;
    }
}
