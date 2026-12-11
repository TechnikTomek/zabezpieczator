using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Zabezpieczator
{
    public class OknoGlowne : Form
    {
        public const string NazwaSzkoly = "Szkoła Podstawowa Nr 6 im. Michała Elwiro Andriollego";

        readonly ListView lista;
        readonly RadioButton rbOdczyt, rbZapis;
        readonly Button btnZabezpiecz, btnOdbezpiecz, btnSprawdz, btnOtworz, btnNapraw;
        readonly TextBox txtLog;
        readonly Label lblStatus;

        static readonly Color Granat = Color.FromArgb(18, 45, 92);
        static readonly Color Zielony = Color.FromArgb(22, 128, 61);
        static readonly Color Czerwony = Color.FromArgb(185, 28, 28);

        public OknoGlowne()
        {
            Text = "Zabezpieczator – " + NazwaSzkoly;
            Font = new Font("Segoe UI", 9.5f);
            ClientSize = new Size(820, 640);
            MinimumSize = new Size(700, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(245, 247, 250);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // --- nagłówek
            var naglowek = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = Granat };
            var tytul = new Label
            {
                Text = "🛡  Zabezpieczator",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 18f),
                AutoSize = true,
                Location = new Point(16, 8)
            };
            var podtytul = new Label
            {
                Text = NazwaSzkoly + "  •  ochrona folderów przed usunięciem",
                ForeColor = Color.FromArgb(200, 214, 240),
                AutoSize = true,
                Location = new Point(20, 48)
            };
            naglowek.Controls.Add(tytul);
            naglowek.Controls.Add(podtytul);

            // --- lista
            var lblLista = new Label { Text = "Zabezpieczone foldery:", AutoSize = true, Location = new Point(14, 88), Font = new Font(Font, FontStyle.Bold) };
            lista = new ListView
            {
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                Location = new Point(14, 110),
                Size = new Size(792, 210),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
            };
            lista.Columns.Add("Folder", 500);
            lista.Columns.Add("Stan", 270);
            lista.DoubleClick += (s, e) => OtworzZaznaczony();

            // --- tryb
            var grupa = new GroupBox
            {
                Text = "Tryb ochrony (dla nowo zabezpieczanego folderu)",
                Location = new Point(14, 328),
                Size = new Size(792, 76),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            rbOdczyt = new RadioButton { Text = "Tylko odczyt – uczniowie mogą otwierać i kopiować pliki, ale niczego nie zmienią ani nie usuną", AutoSize = true, Location = new Point(12, 22), Checked = true };
            rbZapis = new RadioButton { Text = "Odczyt i dodawanie plików – można dodawać i zapisywać pliki, ale nie można ich usuwać ani zmieniać nazw", AutoSize = true, Location = new Point(12, 46) };
            grupa.Controls.Add(rbOdczyt);
            grupa.Controls.Add(rbZapis);

            // --- przyciski
            btnZabezpiecz = Przycisk("Zabezpiecz folder…", 14, Zielony);
            btnOdbezpiecz = Przycisk("Odbezpiecz zaznaczony", 175, Czerwony);
            btnSprawdz = Przycisk("Sprawdź stan", 336, Granat);
            btnNapraw = Przycisk("Napraw wszystkie", 497, Granat);
            btnOtworz = Przycisk("Otwórz folder", 658, Color.DimGray);
            btnZabezpiecz.Click += async (s, e) => await ZabezpieczNowy();
            btnOdbezpiecz.Click += async (s, e) => await OdbezpieczZaznaczony();
            btnSprawdz.Click += (s, e) => Odswiez();
            btnNapraw.Click += async (s, e) => await Wykonaj(() => Ochrona.NaprawWszystkie());
            btnOtworz.Click += (s, e) => OtworzZaznaczony();

            // --- dziennik
            txtLog = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Location = new Point(14, 456),
                Size = new Size(792, 140),
                BackColor = Color.White,
                Font = new Font("Consolas", 9f),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            lblStatus = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 30,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 0, 0),
                BackColor = Color.FromArgb(228, 233, 242),
                Text = "Zalogowano jako: " + Environment.UserDomainName + "\\" + Environment.UserName +
                       (Ochrona.CzyAdministrator() ? "  (administrator)" : "  (BRAK uprawnień administratora!)")
            };

            Controls.AddRange(new Control[] { lista, lblLista, grupa, btnZabezpiecz, btnOdbezpiecz, btnSprawdz, btnNapraw, btnOtworz, txtLog, lblStatus, naglowek });

            Ochrona.Komunikat += linia =>
            {
                if (IsDisposed) return;
                if (InvokeRequired) BeginInvoke((Action)(() => DopiszLog(linia)));
                else DopiszLog(linia);
            };

            Load += (s, e) => Odswiez();
        }

        Button Przycisk(string tekst, int x, Color kolor)
        {
            var b = new Button
            {
                Text = tekst,
                Location = new Point(x, 412),
                Size = new Size(148, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = kolor,
                ForeColor = Color.White,
                Cursor = Cursors.Hand,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        void DopiszLog(string linia)
        {
            txtLog.AppendText(linia + Environment.NewLine);
        }

        void Odswiez()
        {
            lista.BeginUpdate();
            lista.Items.Clear();
            foreach (var w in Ochrona.Lista())
            {
                bool ok;
                string stan = Ochrona.Stan(w.Sciezka, out ok);
                var item = new ListViewItem(new[] { w.Sciezka, stan }) { Tag = w.Sciezka };
                item.ForeColor = ok ? Zielony : Czerwony;
                lista.Items.Add(item);
            }
            lista.EndUpdate();
        }

        string Zaznaczony()
        {
            return lista.SelectedItems.Count > 0 ? (string)lista.SelectedItems[0].Tag : null;
        }

        void OtworzZaznaczony()
        {
            var s = Zaznaczony();
            if (s != null && Directory.Exists(s)) Process.Start("explorer.exe", "\"" + s + "\"");
        }

        async Task Wykonaj(Action akcja)
        {
            UseWaitCursor = true;
            foreach (var b in new[] { btnZabezpiecz, btnOdbezpiecz, btnSprawdz, btnNapraw }) b.Enabled = false;
            try
            {
                await Task.Run(akcja);
            }
            catch (Exception ex)
            {
                Ochrona.Log("BŁĄD: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Zabezpieczator", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                foreach (var b in new[] { btnZabezpiecz, btnOdbezpiecz, btnSprawdz, btnNapraw }) b.Enabled = true;
                UseWaitCursor = false;
                Odswiez();
            }
        }

        async Task ZabezpieczNowy()
        {
            string sciezka;
            using (var dlg = new FolderBrowserDialog { Description = "Wybierz folder, który ma być chroniony przed usunięciem", ShowNewFolderButton = true })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                sciezka = dlg.SelectedPath;
            }
            try { sciezka = Ochrona.SprawdzSciezke(sciezka); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Zabezpieczator", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var tryb = rbZapis.Checked ? TrybOchrony.Zapis : TrybOchrony.Odczyt;
            var ryzyko = Ochrona.RyzykoFolderuNadrzednego(sciezka);
            string ostrzezenie = "";
            if (ryzyko.Count > 0)
            {
                ostrzezenie = "\n\nUWAGA: w folderze nadrzędnym konta: " + string.Join(", ", ryzyko) +
                              " mają prawo usuwania elementów. Nie usuną zawartości, ale mogą przenieść " +
                              "lub zmienić nazwę samego folderu. Najpewniej jest trzymać chronione foldery np. w C:\\ " +
                              "(C:\\Szkola, C:\\Materialy) i dać uczniom skrót na Pulpit.";
            }

            var odp = MessageBox.Show(this,
                "Zabezpieczyć folder:\n" + sciezka + "\n\nTryb: " + Ochrona.OpisTrybu(tryb) +
                "\n\nUczniowie (konta bez uprawnień administratora) nie będą mogli usunąć tego folderu ani plików w środku." +
                ostrzezenie,
                "Zabezpieczator", MessageBoxButtons.YesNo, ryzyko.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question);
            if (odp != DialogResult.Yes) return;

            await Wykonaj(() => Ochrona.Zabezpiecz(sciezka, tryb));
        }

        async Task OdbezpieczZaznaczony()
        {
            var s = Zaznaczony();
            if (s == null)
            {
                MessageBox.Show(this, "Najpierw zaznacz folder na liście.", "Zabezpieczator", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var odp = MessageBox.Show(this,
                "Zdjąć ochronę z folderu:\n" + s + "\n\nFolder i pliki odzyskają zwykłe uprawnienia (dziedziczone z folderu nadrzędnego) i będzie je można usuwać.",
                "Zabezpieczator", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (odp != DialogResult.Yes) return;
            await Wykonaj(() => Ochrona.Odbezpiecz(s));
        }
    }
}
