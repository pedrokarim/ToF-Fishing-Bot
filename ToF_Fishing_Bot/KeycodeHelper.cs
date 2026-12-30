using System.Windows.Forms;

namespace ToF_Fishing_Bot
{
    public class KeycodeHelper
    {
        private static readonly KeysConverter kc = new();

        public static string KeycodeToString(int keyCode)
        {
            if (keyCode == 0) return "Inconnue";
            if (keyCode == 27) return "Échap";
            if (keyCode == 49 && System.Windows.Forms.InputLanguage.CurrentInputLanguage.Culture.Name == "fr-FR") return "& / 1";
            var buttonName = kc.ConvertToString(keyCode) ?? "???";
            return buttonName.ToUpper();
        }
    }
}
