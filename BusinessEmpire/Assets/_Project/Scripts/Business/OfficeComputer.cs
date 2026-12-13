using BusinessEmpire.Core;
using BusinessEmpire.Player;
using BusinessEmpire.UI;

namespace BusinessEmpire.Business
{
    /// <summary>The office desk computer: opens the business apps on a bigger "system" screen.</summary>
    public class OfficeComputer : Interactable
    {
        public override string Prompt => "Use computer";

        public override void Interact(PlayerInteractor who)
        {
            var phone = FindAnyObjectByType<PhoneUI>();
            if (phone != null) phone.Open(computer: true);
        }
    }
}
