using System;
using System.Windows.Forms;

namespace Zabezpieczator
{
    static class Program
    {
        /// <summary>
        /// Uruchomienie bez parametrów otwiera okno.
        /// Tryb wiersza poleceń (np. do skryptów lub GPO):
        ///   Zabezpieczator.exe /zabezpiecz "C:\Szkola\Materialy" [/zapis]
        ///   Zabezpieczator.exe /odbezpiecz "C:\Szkola\Materialy"
        ///   Zabezpieczator.exe /napraw
        ///   Zabezpieczator.exe /odbezpieczwszystkie
        /// Kod wyjścia: 0 = sukces, 1 = błąd, 2 = brak uprawnień administratora.
        /// </summary>
        [STAThread]
        static int Main(string[] args)
        {
            if (!Ochrona.CzyAdministrator())
            {
                MessageBox.Show("Zabezpieczator wymaga uprawnień administratora.\nUruchom program z konta administratora (prawy przycisk → Uruchom jako administrator).",
                    "Zabezpieczator", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 2;
            }

            if (args.Length > 0)
            {
                try
                {
                    string polecenie = args[0].TrimStart('/', '-').ToLowerInvariant();
                    switch (polecenie)
                    {
                        case "zabezpiecz":
                            bool zapis = Array.Exists(args, a => a.TrimStart('/', '-').Equals("zapis", StringComparison.OrdinalIgnoreCase));
                            Ochrona.Zabezpiecz(args[1], zapis ? TrybOchrony.Zapis : TrybOchrony.Odczyt);
                            return 0;
                        case "odbezpiecz":
                            Ochrona.Odbezpiecz(args[1]);
                            return 0;
                        case "odbezpieczwszystkie":
                            Ochrona.OdbezpieczWszystkie();
                            return 0;
                        case "napraw":
                            Ochrona.NaprawWszystkie();
                            return 0;
                        default:
                            Ochrona.Log("Nieznane polecenie: " + args[0]);
                            return 1;
                    }
                }
                catch (Exception ex)
                {
                    Ochrona.Log("BŁĄD: " + ex.Message);
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new OknoGlowne());
            return 0;
        }
    }
}
