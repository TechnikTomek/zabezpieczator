using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace Zabezpieczator
{
    public enum TrybOchrony
    {
        /// <summary>Uczniowie mogą tylko otwierać i kopiować pliki.</summary>
        Odczyt,
        /// <summary>Uczniowie mogą też dodawać nowe pliki i zapisywać zmiany, ale nie usuwać ani zmieniać nazw.</summary>
        Zapis
    }

    public class WpisFolderu
    {
        public string Sciezka;
        public TrybOchrony Tryb;
    }

    /// <summary>
    /// Cała logika ochrony folderów oparta na uprawnieniach NTFS.
    ///
    /// Zasada działania:
    ///  - właścicielem folderu i wszystkiego w środku zostaje grupa Administratorzy,
    ///  - folder przestaje dziedziczyć uprawnienia z folderu nadrzędnego,
    ///  - Administratorzy i SYSTEM mają pełną kontrolę,
    ///  - Użytkownicy (uczniowie) dostają tylko odczyt (lub odczyt + zapis) BEZ prawa "Usuwanie"
    ///    i BEZ prawa "Usuwanie podfolderów i plików",
    ///  - wpis OWNER RIGHTS odbiera twórcy pliku ukryte prawo do zmiany uprawnień,
    ///    więc uczeń nie może sobie "oddać" prawa usuwania nawet do pliku, który sam dodał.
    /// Konto administratora (po potwierdzeniu UAC) nadal może wszystko usunąć.
    /// </summary>
    public static class Ochrona
    {
        public static readonly SecurityIdentifier SidAdministratorzy = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        public static readonly SecurityIdentifier SidSystem = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        public static readonly SecurityIdentifier SidUzytkownicy = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
        public static readonly SecurityIdentifier SidOwnerRights = new SecurityIdentifier("S-1-3-4");
        static readonly SecurityIdentifier SidTrustedInstaller = new SecurityIdentifier("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");
        static readonly SecurityIdentifier SidCreatorOwner = new SecurityIdentifier(WellKnownSidType.CreatorOwnerSid, null);

        const FileSystemRights PrawaUsuwania = FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles;
        const int GenericAll = 0x10000000;

        public static readonly string KatalogDanych = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Zabezpieczator");
        static readonly string PlikListy = Path.Combine(KatalogDanych, "foldery.txt");
        static readonly string PlikDziennika = Path.Combine(KatalogDanych, "dziennik.log");

        public static event Action<string> Komunikat;

        public static void Log(string tekst)
        {
            string linia = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + tekst;
            try
            {
                Directory.CreateDirectory(KatalogDanych);
                File.AppendAllText(PlikDziennika, linia + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
            var k = Komunikat;
            if (k != null) k(linia);
        }

        public static bool CzyAdministrator()
        {
            using (var id = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }

        // ------------------------------------------------------------------ ścieżki

        public static string SprawdzSciezke(string sciezka)
        {
            if (string.IsNullOrWhiteSpace(sciezka)) throw new ArgumentException("Nie podano ścieżki.");
            string pelna = Path.GetFullPath(sciezka.Trim().Trim('"')).TrimEnd('\\');
            if (!Directory.Exists(pelna)) throw new DirectoryNotFoundException("Folder nie istnieje: " + pelna);

            string korzen = (Path.GetPathRoot(pelna) ?? "").TrimEnd('\\');
            if (string.Equals(pelna, korzen, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Nie można zabezpieczyć całego dysku. Wybierz konkretny folder.");

            var zakazane = new List<string>
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            };
            foreach (var z in zakazane.Where(z => !string.IsNullOrEmpty(z)))
            {
                string zz = z.TrimEnd('\\');
                if (string.Equals(pelna, zz, StringComparison.OrdinalIgnoreCase) ||
                    pelna.StartsWith(zz + "\\", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Ze względów bezpieczeństwa nie można zabezpieczać folderów systemowych:\n" + zz);
            }

            string profile = Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            if (!string.IsNullOrEmpty(profile))
            {
                profile = profile.TrimEnd('\\');
                string rodzic = (Path.GetDirectoryName(pelna) ?? "").TrimEnd('\\');
                if (string.Equals(pelna, profile, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(rodzic, profile, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Nie można zabezpieczyć całego profilu użytkownika ani folderu Users.\nWybierz folder wewnątrz profilu, np. na Pulpicie.");
            }
            if (pelna.IndexOf("\\AppData", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new InvalidOperationException("Nie można zabezpieczać folderów AppData – mogłoby to zepsuć programy.");

            return pelna;
        }

        // ------------------------------------------------------------------ zabezpieczanie

        public static void Zabezpiecz(string sciezka, TrybOchrony tryb)
        {
            sciezka = SprawdzSciezke(sciezka);
            Log("Zabezpieczanie: " + sciezka + " (tryb: " + OpisTrybu(tryb) + ")");
            UstawAcl(sciezka, tryb);
            ZapiszNaLiscie(sciezka, tryb);
            Log("Gotowe – folder zabezpieczony: " + sciezka);
        }

        static void UstawAcl(string sciezka, TrybOchrony tryb)
        {
            // 1. Właściciel = Administratorzy (dla folderu i całej zawartości).
            int kod = Icacls("\"" + sciezka + "\" /setowner *S-1-5-32-544 /T /C /Q");
            if (kod != 0) Log("Uwaga: nie wszystkim plikom udało się zmienić właściciela (kod " + kod + ").");

            // 2. Nowa lista uprawnień folderu głównego.
            FileSystemRights prawaUczniow = FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize;
            if (tryb == TrybOchrony.Zapis) prawaUczniow |= FileSystemRights.Write;

            var dziedzicz = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            var ds = new DirectorySecurity();
            ds.SetOwner(SidAdministratorzy);
            ds.SetAccessRuleProtection(true, false);
            ds.AddAccessRule(new FileSystemAccessRule(SidAdministratorzy, FileSystemRights.FullControl, dziedzicz, PropagationFlags.None, AccessControlType.Allow));
            ds.AddAccessRule(new FileSystemAccessRule(SidSystem, FileSystemRights.FullControl, dziedzicz, PropagationFlags.None, AccessControlType.Allow));
            ds.AddAccessRule(new FileSystemAccessRule(SidUzytkownicy, prawaUczniow, dziedzicz, PropagationFlags.None, AccessControlType.Allow));
            ds.AddAccessRule(new FileSystemAccessRule(SidOwnerRights, prawaUczniow, dziedzicz, PropagationFlags.None, AccessControlType.Allow));
            Directory.SetAccessControl(sciezka, ds);

            // 3. Zawartość: usuń własne wpisy i dziedzicz wyłącznie z chronionego folderu.
            bool maZawartosc;
            try { maZawartosc = Directory.EnumerateFileSystemEntries(sciezka).Any(); }
            catch { maZawartosc = true; }
            if (maZawartosc)
            {
                kod = Icacls("\"" + sciezka + "\\*\" /reset /T /C /Q");
                if (kod != 0) Log("Uwaga: część plików w środku nie przyjęła nowych uprawnień (kod " + kod + "). Sprawdź, czy któryś plik nie jest otwarty.");
            }
        }

        public static void Odbezpiecz(string sciezka)
        {
            string pelna = Path.GetFullPath(sciezka.Trim().Trim('"')).TrimEnd('\\');
            Log("Odbezpieczanie: " + pelna);
            if (Directory.Exists(pelna))
            {
                int kod = Icacls("\"" + pelna + "\" /reset /T /C /Q");
                if (kod != 0) Log("Uwaga: nie wszystkie pliki udało się odblokować (kod " + kod + ").");
            }
            UsunZListy(pelna);
            Log("Gotowe – folder ma znowu zwykłe uprawnienia: " + pelna);
        }

        static int Icacls(string argumenty)
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "icacls.exe"), argumenty)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (var p = Process.Start(psi))
            {
                p.StandardOutput.ReadToEnd();
                p.StandardError.ReadToEnd();
                p.WaitForExit();
                return p.ExitCode;
            }
        }

        // ------------------------------------------------------------------ stan

        public static string Stan(string sciezka, out bool ok)
        {
            ok = false;
            if (!Directory.Exists(sciezka)) return "Folder nie istnieje";
            DirectorySecurity ds;
            try { ds = Directory.GetAccessControl(sciezka); }
            catch (Exception ex) { return "Błąd odczytu: " + ex.Message; }

            if (!ds.AreAccessRulesProtected) return "NIEZABEZPIECZONY";

            bool zapis = false;
            foreach (FileSystemAccessRule r in ds.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            {
                var sid = (SecurityIdentifier)r.IdentityReference;
                if (r.AccessControlType != AccessControlType.Allow) continue;
                if (sid.Equals(SidAdministratorzy) || sid.Equals(SidSystem)) continue;
                int prawa = (int)r.FileSystemRights;
                if ((r.FileSystemRights & PrawaUsuwania) != 0 || (prawa & GenericAll) != 0)
                    return "NARUSZONY – ktoś może usuwać (" + Nazwa(sid) + ")";
                if ((r.FileSystemRights & FileSystemRights.WriteData) != 0) zapis = true;
            }
            ok = true;
            return zapis ? "Zabezpieczony – zapis bez usuwania" : "Zabezpieczony – tylko odczyt";
        }

        /// <summary>
        /// Zwraca nazwy kont, które w folderze NADRZĘDNYM mają prawo "Usuwanie podfolderów i plików".
        /// Takie konto nie usunie zawartości, ale mogłoby przenieść lub zmienić nazwę samego folderu.
        /// </summary>
        public static List<string> RyzykoFolderuNadrzednego(string sciezka)
        {
            var wynik = new List<string>();
            string rodzic = Path.GetDirectoryName(sciezka.TrimEnd('\\'));
            if (string.IsNullOrEmpty(rodzic)) return wynik;
            try
            {
                var ds = Directory.GetAccessControl(rodzic);
                foreach (FileSystemAccessRule r in ds.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                {
                    var sid = (SecurityIdentifier)r.IdentityReference;
                    if (r.AccessControlType != AccessControlType.Allow) continue;
                    if ((r.PropagationFlags & PropagationFlags.InheritOnly) != 0) continue;
                    if (sid.Equals(SidAdministratorzy) || sid.Equals(SidSystem) || sid.Equals(SidTrustedInstaller) || sid.Equals(SidCreatorOwner)) continue;
                    if ((r.FileSystemRights & FileSystemRights.DeleteSubdirectoriesAndFiles) != 0 || ((int)r.FileSystemRights & GenericAll) != 0)
                    {
                        string n = Nazwa(sid);
                        if (!wynik.Contains(n)) wynik.Add(n);
                    }
                }
            }
            catch { }
            return wynik;
        }

        static string Nazwa(SecurityIdentifier sid)
        {
            try { return sid.Translate(typeof(NTAccount)).Value; }
            catch { return sid.Value; }
        }

        public static string OpisTrybu(TrybOchrony t)
        {
            return t == TrybOchrony.Zapis ? "odczyt i dodawanie plików, bez usuwania" : "tylko odczyt";
        }

        // ------------------------------------------------------------------ lista folderów

        static void PrzygotujKatalogDanych()
        {
            Directory.CreateDirectory(KatalogDanych);
            try
            {
                // Lista i dziennik: tylko administratorzy mogą je zmieniać.
                var ds = new DirectorySecurity();
                ds.SetAccessRuleProtection(true, false);
                var dz = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
                ds.AddAccessRule(new FileSystemAccessRule(SidAdministratorzy, FileSystemRights.FullControl, dz, PropagationFlags.None, AccessControlType.Allow));
                ds.AddAccessRule(new FileSystemAccessRule(SidSystem, FileSystemRights.FullControl, dz, PropagationFlags.None, AccessControlType.Allow));
                ds.AddAccessRule(new FileSystemAccessRule(SidUzytkownicy, FileSystemRights.ReadAndExecute, dz, PropagationFlags.None, AccessControlType.Allow));
                Directory.SetAccessControl(KatalogDanych, ds);
            }
            catch { }
        }

        public static List<WpisFolderu> Lista()
        {
            var wynik = new List<WpisFolderu>();
            if (!File.Exists(PlikListy)) return wynik;
            foreach (var linia in File.ReadAllLines(PlikListy, Encoding.UTF8))
            {
                var cz = linia.Split('|');
                if (cz.Length == 0 || string.IsNullOrWhiteSpace(cz[0])) continue;
                wynik.Add(new WpisFolderu
                {
                    Sciezka = cz[0],
                    Tryb = cz.Length > 1 && cz[1] == "Zapis" ? TrybOchrony.Zapis : TrybOchrony.Odczyt
                });
            }
            return wynik;
        }

        static void ZapiszListe(List<WpisFolderu> lista)
        {
            PrzygotujKatalogDanych();
            File.WriteAllLines(PlikListy, lista.Select(w => w.Sciezka + "|" + w.Tryb), Encoding.UTF8);
        }

        static void ZapiszNaLiscie(string sciezka, TrybOchrony tryb)
        {
            var l = Lista();
            l.RemoveAll(w => string.Equals(w.Sciezka, sciezka, StringComparison.OrdinalIgnoreCase));
            l.Add(new WpisFolderu { Sciezka = sciezka, Tryb = tryb });
            ZapiszListe(l);
        }

        static void UsunZListy(string sciezka)
        {
            var l = Lista();
            l.RemoveAll(w => string.Equals(w.Sciezka, sciezka, StringComparison.OrdinalIgnoreCase));
            ZapiszListe(l);
        }

        /// <summary>Zdejmuje ochronę ze wszystkich folderów z listy (używane przy odinstalowaniu).</summary>
        public static void OdbezpieczWszystkie()
        {
            foreach (var w in Lista()) Odbezpiecz(w.Sciezka);
            Log("Zdjęto ochronę ze wszystkich folderów.");
        }

        /// <summary>Ponownie nakłada ochronę na wszystkie foldery z listy (np. po zmianach zrobionych ręcznie).</summary>
        public static void NaprawWszystkie()
        {
            foreach (var w in Lista())
            {
                if (!Directory.Exists(w.Sciezka)) { Log("Pominięto (brak folderu): " + w.Sciezka); continue; }
                Log("Ponowne zabezpieczanie: " + w.Sciezka);
                UstawAcl(w.Sciezka, w.Tryb);
            }
            Log("Zakończono ponowne zabezpieczanie wszystkich folderów.");
        }
    }
}
