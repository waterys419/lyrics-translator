using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace LyricsTranslator
{
    internal sealed class Language
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public Language(string code, string name) { Code = code; Name = name; }
        public override string ToString() { return Name; }
    }

    internal static class Program
    {
        private const string Api = "https://api.mymemory.translated.net/get";
        private static readonly HttpClient Http = new HttpClient();

        private static readonly Language[] AllLanguages =
        {
            new Language("en", "English"),
            new Language("de", "German"),
            new Language("es", "Spanish"),
            new Language("fr", "French"),
            new Language("it", "Italian"),
            new Language("pt", "Portuguese"),
            new Language("ru", "Russian"),
            new Language("ja", "Japanese"),
            new Language("ko", "Korean"),
            new Language("zh-CN", "Chinese"),
            new Language("no", "Norwegian"),
            new Language("sv", "Swedish"),
            new Language("nl", "Dutch"),
            new Language("pl", "Polish"),
            new Language("la", "Latin")
        };

        [STAThread]
        private static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            if (args.Length > 0 && string.Equals(args[0], "--selftest", StringComparison.OrdinalIgnoreCase))
            {
                RunSelfTest();
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }

        private static void RunSelfTest()
        {
            string path = Path.Combine(Path.GetTempPath(), "lyrics-translator-selftest.txt");
            try
            {
                string text = Http.GetStringAsync(Api + "?q=Hallo&langpair=de%7Cen").Result;
                JavaScriptSerializer json = new JavaScriptSerializer();
                Dictionary<string, object> data = json.Deserialize<Dictionary<string, object>>(text);
                Dictionary<string, object> response = data["responseData"] as Dictionary<string, object>;
                string translated = response == null ? null : response["translatedText"] as string;
                if (string.IsNullOrEmpty(translated))
                    throw new Exception("No translatedText in response");
                File.WriteAllText(path, "OK " + translated + " languages=" + AllLanguages.Length, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                File.WriteAllText(path, "ERROR " + ex.ToString(), Encoding.UTF8);
            }
        }

        internal static Language[] Languages { get { return AllLanguages; } }
        internal static string ApiUrl { get { return Api; } }
        internal static HttpClient Client { get { return Http; } }
    }

    internal sealed class MainForm : Form, IMessageFilter
    {
        private const int MinFontSize = 9;
        private const int MaxFontSize = 28;
        private const int DefaultFontSize = 12;
        private const int WmMouseWheel = 0x020A;

        private readonly ComboBox sourceBox;
        private readonly ComboBox targetBox;
        private readonly ComboBox fontSizeBox;
        private readonly Button decreaseFontButton;
        private readonly Button increaseFontButton;
        private readonly TextBox lyricsBox;
        private readonly DataGridView grid;
        private readonly Button translateButton;
        private readonly Button clearButton;
        private readonly Label status;
        private readonly Dictionary<string, string> cache;
        private readonly string cachePath;
        private readonly string fontSizePath;
        private Font activeTextFont;
        private Font activeHeaderFont;
        private int currentFontSize;
        private int wheelRemainder;
        private bool updatingFontUi;
        private bool running;

        public MainForm()
        {
            Text = "Lyrics Translator";
            Width = 1000;
            Height = 700;
            MinimumSize = new Size(700, 500);
            StartPosition = FormStartPosition.CenterScreen;

            string appDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "LyricsTranslator");
            cachePath = Path.Combine(appDir, "cache.json");
            fontSizePath = Path.Combine(appDir, "font-size.txt");
            cache = LoadCache();
            currentFontSize = LoadFontSize();

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 4;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            Controls.Add(layout);

            FlowLayoutPanel tools = new FlowLayoutPanel();
            tools.Dock = DockStyle.Fill;
            tools.AutoSize = true;
            tools.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tools.WrapContents = true;
            tools.Padding = new Padding(8, 7, 8, 4);
            tools.Controls.Add(new Label { Text = "Lyrics language", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
            sourceBox = new ComboBox();
            sourceBox.DropDownStyle = ComboBoxStyle.DropDownList;
            sourceBox.Width = 150;
            sourceBox.Items.Add(new Language("auto", "Auto-detect"));
            foreach (Language language in Program.Languages) sourceBox.Items.Add(language);
            sourceBox.SelectedIndex = 0;
            tools.Controls.Add(sourceBox);
            tools.Controls.Add(new Label { Text = "Translate to", AutoSize = true, Margin = new Padding(15, 7, 3, 3) });
            targetBox = new ComboBox();
            targetBox.DropDownStyle = ComboBoxStyle.DropDownList;
            targetBox.Width = 150;
            foreach (Language language in Program.Languages) targetBox.Items.Add(language);
            targetBox.SelectedIndex = 0;
            tools.Controls.Add(targetBox);
            translateButton = new Button { Text = "Translate", Width = 100, Height = 26 };
            translateButton.Click += TranslateClicked;
            tools.Controls.Add(translateButton);
            clearButton = new Button { Text = "Clear", Width = 80, Height = 26 };
            clearButton.Click += ClearClicked;
            tools.Controls.Add(clearButton);

            tools.Controls.Add(new Label { Text = "Text size", AutoSize = true, Margin = new Padding(12, 7, 3, 3) });
            decreaseFontButton = new Button { Text = "A-", Width = 34, Height = 26, Margin = new Padding(2, 3, 2, 3) };
            decreaseFontButton.Click += delegate { SetFontSize(currentFontSize - 1, true); };
            tools.Controls.Add(decreaseFontButton);

            fontSizeBox = new ComboBox();
            fontSizeBox.DropDownStyle = ComboBoxStyle.DropDownList;
            fontSizeBox.Width = 64;
            fontSizeBox.Margin = new Padding(2, 4, 2, 3);
            for (int size = MinFontSize; size <= MaxFontSize; size++)
                fontSizeBox.Items.Add(size.ToString() + " pt");
            fontSizeBox.SelectedIndexChanged += FontSizeBoxChanged;
            tools.Controls.Add(fontSizeBox);

            increaseFontButton = new Button { Text = "A+", Width = 34, Height = 26, Margin = new Padding(2, 3, 3, 3) };
            increaseFontButton.Click += delegate { SetFontSize(currentFontSize + 1, true); };
            tools.Controls.Add(increaseFontButton);

            layout.Controls.Add(tools, 0, 0);

            lyricsBox = new TextBox();
            lyricsBox.Multiline = true;
            lyricsBox.ScrollBars = ScrollBars.Vertical;
            lyricsBox.AcceptsReturn = true;
            lyricsBox.Dock = DockStyle.Fill;
            lyricsBox.Margin = new Padding(8, 2, 8, 8);
            layout.Controls.Add(lyricsBox, 0, 1);

            grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.RowHeadersVisible = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.Columns.Add("source", "Original");
            grid.Columns.Add("translation", "Translation");
            grid.Columns[0].FillWeight = 50;
            grid.Columns[1].FillWeight = 50;
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.DefaultCellStyle.Padding = new Padding(4, 3, 4, 3);
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            grid.Margin = new Padding(8, 0, 8, 8);
            layout.Controls.Add(grid, 0, 2);

            status = new Label();
            status.Dock = DockStyle.Fill;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.Padding = new Padding(10, 0, 10, 0);
            status.Text = "Paste lyrics, choose languages, then Translate.";
            layout.Controls.Add(status, 0, 3);

            SetFontSize(currentFontSize, false);
            Application.AddMessageFilter(this);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Application.RemoveMessageFilter(this);
            }
            base.Dispose(disposing);
            if (disposing)
            {
                if (activeTextFont != null)
                {
                    activeTextFont.Dispose();
                    activeTextFont = null;
                }
                if (activeHeaderFont != null)
                {
                    activeHeaderFont.Dispose();
                    activeHeaderFont = null;
                }
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData & Keys.Control) == Keys.Control && (keyData & Keys.Alt) == 0)
            {
                Keys keyCode = keyData & Keys.KeyCode;
                if (keyCode == Keys.Oemplus || keyCode == Keys.Add)
                {
                    SetFontSize(currentFontSize + 1, true);
                    return true;
                }
                if (keyCode == Keys.OemMinus || keyCode == Keys.Subtract)
                {
                    SetFontSize(currentFontSize - 1, true);
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg == WmMouseWheel &&
                Enabled &&
                (Control.ModifierKeys & Keys.Control) == Keys.Control &&
                (Control.ModifierKeys & Keys.Alt) == 0)
            {
                Control target = Control.FromChildHandle(m.HWnd);
                if (target != null && target.FindForm() == this)
                {
                    int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                    if (delta != 0)
                    {
                        if ((wheelRemainder > 0 && delta < 0) || (wheelRemainder < 0 && delta > 0))
                            wheelRemainder = 0;
                        wheelRemainder += delta;
                        int step = 0;
                        while (wheelRemainder >= 120) { wheelRemainder -= 120; step++; }
                        while (wheelRemainder <= -120) { wheelRemainder += 120; step--; }
                        if (step != 0) SetFontSize(currentFontSize + step, true);
                        return true;
                    }
                }
            }
            return false;
        }

        private void FontSizeBoxChanged(object sender, EventArgs e)
        {
            if (updatingFontUi || fontSizeBox.SelectedIndex < 0) return;
            SetFontSize(MinFontSize + fontSizeBox.SelectedIndex, true);
        }

        private void SetFontSize(int size, bool save)
        {
            int clamped = Math.Max(MinFontSize, Math.Min(MaxFontSize, size));
            if (activeTextFont != null && clamped == currentFontSize) return;
            currentFontSize = clamped;

            Font newTextFont = new Font("Segoe UI", (float)clamped);
            int headerSize = Math.Max(10, Math.Min(18, clamped));
            Font newHeaderFont = new Font("Segoe UI", (float)headerSize);

            Font oldTextFont = activeTextFont;
            Font oldHeaderFont = activeHeaderFont;

            lyricsBox.Font = newTextFont;
            grid.Font = newTextFont;
            grid.DefaultCellStyle.Font = newTextFont;
            grid.ColumnHeadersDefaultCellStyle.Font = newHeaderFont;
            grid.RowTemplate.Height = Math.Max(24, (int)Math.Ceiling(newTextFont.GetHeight()) + 10);
            grid.AutoResizeColumnHeadersHeight();
            grid.AutoResizeRows(DataGridViewAutoSizeRowsMode.AllCells);
            grid.Invalidate();

            activeTextFont = newTextFont;
            activeHeaderFont = newHeaderFont;
            if (oldTextFont != null) oldTextFont.Dispose();
            if (oldHeaderFont != null) oldHeaderFont.Dispose();

            updatingFontUi = true;
            try
            {
                int index = clamped - MinFontSize;
                if (index >= 0 && index < fontSizeBox.Items.Count && fontSizeBox.SelectedIndex != index)
                    fontSizeBox.SelectedIndex = index;
                decreaseFontButton.Enabled = clamped > MinFontSize;
                increaseFontButton.Enabled = clamped < MaxFontSize;
            }
            finally
            {
                updatingFontUi = false;
            }

            if (save) SaveFontSize(clamped);
        }

        private int LoadFontSize()
        {
            try
            {
                if (!File.Exists(fontSizePath)) return DefaultFontSize;
                string raw = File.ReadAllText(fontSizePath, Encoding.UTF8).Trim();
                int parsed;
                if (int.TryParse(raw, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out parsed))
                    return Math.Max(MinFontSize, Math.Min(MaxFontSize, parsed));
            }
            catch
            {
                // Ignore unreadable settings and use the default size.
            }
            return DefaultFontSize;
        }

        private void SaveFontSize(int size)
        {
            try
            {
                string directory = Path.GetDirectoryName(fontSizePath);
                if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(fontSizePath, size.ToString(System.Globalization.CultureInfo.InvariantCulture), Encoding.UTF8);
            }
            catch
            {
                // A read-only profile must not stop translation.
            }
        }

        private Dictionary<string, string> LoadCache()
        {
            try
            {
                if (!File.Exists(cachePath)) return new Dictionary<string, string>();
                string text = File.ReadAllText(cachePath, Encoding.UTF8);
                JavaScriptSerializer json = new JavaScriptSerializer();
                Dictionary<string, string> loaded = json.Deserialize<Dictionary<string, string>>(text);
                return loaded ?? new Dictionary<string, string>();
            }
            catch
            {
                return new Dictionary<string, string>();
            }
        }

        private void SaveCache()
        {
            try
            {
                string directory = Path.GetDirectoryName(cachePath);
                if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
                JavaScriptSerializer json = new JavaScriptSerializer();
                File.WriteAllText(cachePath, json.Serialize(cache), Encoding.UTF8);
            }
            catch
            {
                // A read-only profile must not stop translation.
            }
        }

        private void ClearClicked(object sender, EventArgs e)
        {
            if (running) return;
            lyricsBox.Clear();
            grid.Rows.Clear();
            status.Text = "Cleared.";
        }

        private async void TranslateClicked(object sender, EventArgs e)
        {
            if (running) return;
            string[] lines = SplitLines(lyricsBox.Text);
            if (lines.Length == 0)
            {
                status.Text = "Paste some lyrics first.";
                return;
            }

            Language selected = sourceBox.SelectedItem as Language;
            string source = selected == null ? "de" : selected.Code;
            if (source == "auto") source = DetectLanguage(string.Join("\n", lines));
            Language targetLanguage = targetBox.SelectedItem as Language;
            string target = targetLanguage == null ? "en" : targetLanguage.Code;
            if (source == target)
            {
                status.Text = "Source and target languages are the same.";
                return;
            }

            grid.Rows.Clear();
            foreach (string line in lines)
            {
                int index = grid.Rows.Add(line, "Waiting...");
                grid.Rows[index].Tag = line;
            }

            running = true;
            translateButton.Enabled = false;
            int cached = 0;
            bool failed = false;
            try
            {
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    status.Text = string.Format("Translating line {0} of {1}...", i + 1, lines.Length);
                    string key = source + "|" + target + "|" + line;
                    bool fromCache = cache.ContainsKey(key);
                    try
                    {
                        string translated = await TranslateLine(line, source, target, key);
                        grid.Rows[i].Cells[1].Value = translated;
                        if (fromCache) cached++;
                    }
                    catch (Exception ex)
                    {
                        grid.Rows[i].Cells[1].Value = "Translation failed.";
                        failed = true;
                        MessageBox.Show(this, "Translation failed.\n\n" + ex.Message + "\n\nCheck your internet connection or try again.",
                            "Lyrics Translator", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        break;
                    }
                    if (i < lines.Length - 1) await Task.Delay(450);
                }
            }
            finally
            {
                running = false;
                translateButton.Enabled = true;
            }

            if (failed) status.Text = "Stopped after a translation error.";
            else
            {
                string languageName = LanguageName(source);
                status.Text = string.Format("Translated {0} line{1} from {2} to {3}.{4}",
                    lines.Length, lines.Length == 1 ? "" : "s", languageName, LanguageName(target),
                    cached > 0 ? " " + cached + " came from the local cache." : "");
            }
        }

        private async Task<string> TranslateLine(string line, string source, string target, string key)
        {
            if (cache.ContainsKey(key)) return cache[key];
            string url = Program.ApiUrl + "?q=" + Uri.EscapeDataString(line) +
                         "&langpair=" + Uri.EscapeDataString(source + "|" + target);
            string text = await Program.Client.GetStringAsync(url);
            JavaScriptSerializer json = new JavaScriptSerializer();
            Dictionary<string, object> data = json.Deserialize<Dictionary<string, object>>(text);
            Dictionary<string, object> response = data.ContainsKey("responseData")
                ? data["responseData"] as Dictionary<string, object> : null;
            string translated = response != null && response.ContainsKey("translatedText")
                ? response["translatedText"] as string : null;
            if (string.IsNullOrEmpty(translated))
            {
                string detail = data.ContainsKey("responseDetails") ? Convert.ToString(data["responseDetails"]) : "";
                throw new Exception(string.IsNullOrEmpty(detail) ? "The service returned no translation." : detail);
            }
            translated = WebUtility.HtmlDecode(translated);
            cache[key] = translated;
            SaveCache();
            return translated;
        }

        private static string[] SplitLines(string text)
        {
            string[] raw = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            List<string> lines = new List<string>();
            foreach (string line in raw)
            {
                string trimmed = line.Trim();
                if (trimmed.Length > 0) lines.Add(trimmed);
            }
            return lines.ToArray();
        }

        private static string DetectLanguage(string text)
        {
            string low = text.ToLowerInvariant();
            Dictionary<string, int> score = new Dictionary<string, int>();
            foreach (Language language in Program.Languages)
                if (language.Code != "en") score[language.Code] = 0;

            score["de"] += Count(low, @"[\u00e4\u00f6\u00fc\u00df]") * 2;
            score["es"] += Count(low, @"[\u00f1\u00e1\u00e9\u00ed\u00f3\u00fa\u00bf\u00a1]") * 2;
            score["fr"] += Count(low, @"[\u00e0\u00e2\u00e7\u00e9\u00e8\u00ea\u00eb\u00ee\u00ef\u00f4\u00f9\u00fb\u00fc\u00ff\u0153]") * 2;
            score["it"] += Count(low, @"[\u00e0\u00e8\u00e9\u00ec\u00f2\u00f9]") * 2;
            score["pt"] += Count(low, @"[\u00e3\u00f5\u00e1\u00e2\u00ea\u00f4\u00e7]") * 3;
            score["pl"] += Count(low, @"[\u0105\u0107\u0119\u0142\u0144\u00f3\u015b\u017a\u017c]") * 3;
            score["no"] += Count(low, @"[\u00e6\u00f8\u00e5]") * 2;
            score["sv"] += Count(low, @"[\u00e5\u00e4\u00f6]") * 2;
            score["ru"] += Count(low, @"[\u0400-\u04ff]") * 4;
            score["ja"] += Count(low, @"[\u3040-\u30ff]") * 6;
            score["ko"] += Count(low, @"[\uac00-\ud7af]") * 6;
            score["zh-CN"] += Count(low, @"[\u4e00-\u9fff]") * 6;

            AddWords(score, "de", low, @"\b(der|die|das|und|ich|nicht|ist|ein|eine|mit|f\u00fcr|auf|du|wir|sie|zu|den|dem|des)\b", 1);
            AddWords(score, "es", low, @"\b(el|la|los|las|y|que|en|es|un|una|por|para|con|de|del|mi|tu|no|yo|nosotros)\b", 1);
            AddWords(score, "fr", low, @"\b(le|la|les|des|et|je|tu|il|elle|nous|vous|ils|elles|est|pas|une|un|du|dans|pour|avec)\b", 1);
            AddWords(score, "it", low, @"\b(il|lo|la|gli|le|di|che|e|un|una|non|sono|per|con|del|della|mi|ti|ci)\b", 1);
            AddWords(score, "pt", low, @"\b(o|a|os|as|um|uma|que|em|para|com|n\u00e3o|do|da|dos|das|eu|voc\u00ea|ele|ela)\b", 1);
            AddWords(score, "nl", low, @"\b(de|het|een|en|van|ik|niet|is|dat|die|met|voor|op|je|wij|zij)\b", 1);
            AddWords(score, "no", low, @"\b(og|er|ikke|jeg|det|som|p\u00e5|med|for|til|av|en|et|den|de)\b", 1);
            AddWords(score, "sv", low, @"\b(och|är|inte|jag|det|som|p\u00e5|med|f\u00f6r|till|av|en|ett|den|de)\b", 1);
            AddWords(score, "pl", low, @"\b(i|nie|jest|na|do|z|w|si\u0119|to|że|jak|dla|od|przez)\b", 1);
            AddWords(score, "la", low, @"\b(et|in|est|non|qui|quae|quod|cum|ad|de|ex|per|sed|si)\b", 1);

            int best = -1;
            string bestCode = "de";
            foreach (KeyValuePair<string, int> item in score)
            {
                if (item.Value > best)
                {
                    best = item.Value;
                    bestCode = item.Key;
                }
            }
            return best > 0 ? bestCode : "de";
        }

        private static int Count(string text, string pattern)
        {
            return Regex.Matches(text, pattern, RegexOptions.IgnoreCase).Count;
        }

        private static void AddWords(Dictionary<string, int> score, string code, string text, string pattern, int weight)
        {
            score[code] += Regex.Matches(text, pattern, RegexOptions.IgnoreCase).Count * weight;
        }

        private static string LanguageName(string code)
        {
            foreach (Language language in Program.Languages)
                if (language.Code == code) return language.Name;
            return code;
        }
    }
}
