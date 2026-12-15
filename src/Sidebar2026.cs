/*
 * Sidebar 2026 — hospedeiro moderno de gadgets para Windows.
 *
 * Motor: WebView2 (Chromium).  Shell: ui/shell.html (um gadget por janela: ?id=<gadget>).
 * API de compatibilidade: ui/system-shim.js (System.Gadget + ActiveXObject básico).
 *
 * Arquitetura:
 *   SidebarApp (ApplicationContext) — bandeja, config, ambiente WebView2, janelas
 *   GadgetForm — uma janela transparente (região arredondada) por gadget, com posição
 *                independente; recebe o shell com um único gadget.
 *   SettingsForm — janela de opções do gadget.
 *
 * Compilado com o csc.exe do .NET Framework 4.x (C# 5).
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Sidebar2026
{
    internal static class Program
    {
        internal const string ShowEventName = "Sidebar2026_ShowEvent";

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            bool created;
            using (Mutex mutex = new Mutex(true, "Sidebar2026_SingleInstance", out created))
            {
                if (!created)
                {
                    /* Segunda execução: avisa a instância ativa para mostrar as janelas. */
                    try
                    {
                        EventWaitHandle ev = EventWaitHandle.OpenExisting(ShowEventName);
                        ev.Set();
                        ev.Close();
                    }
                    catch (Exception) { }
                    return;
                }
                try { SetProcessDPIAware(); } catch (Exception) { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (SidebarApp app = new SidebarApp())
                {
                    Application.Run(app);
                }
            }
        }
    }

    internal static class Util
    {
        public static string GetStr(Dictionary<string, object> d, string key, string def)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null) return Convert.ToString(v);
            return def;
        }

        public static int GetInt(Dictionary<string, object> d, string key, int def)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToInt32(v); } catch (Exception) { }
            }
            return def;
        }

        public static bool GetBool(Dictionary<string, object> d, string key, bool def)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToBoolean(v); } catch (Exception) { }
            }
            return def;
        }

        public static Color ParseHexColor(string hex, Color fallback)
        {
            try
            {
                string h = (hex ?? "").Trim();
                if (h.StartsWith("#")) h = h.Substring(1);
                if (h.Length == 6)
                {
                    int r = Convert.ToInt32(h.Substring(0, 2), 16);
                    int g = Convert.ToInt32(h.Substring(2, 2), 16);
                    int b = Convert.ToInt32(h.Substring(4, 2), 16);
                    return Color.FromArgb(r, g, b);
                }
            }
            catch (Exception) { }
            return fallback;
        }

        public static string ToHexColor(Color c)
        {
            return "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2");
        }

        public static GraphicsPath RoundRectPath(int x, int y, int w, int h, int r)
        {
            GraphicsPath p = new GraphicsPath();
            if (r < 1) { p.AddRectangle(new Rectangle(x, y, w, h)); return p; }
            if (r > w / 2) r = w / 2;
            if (r > h / 2) r = h / 2;
            int d = r * 2;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Region BuildRegion(Dictionary<string, object> msg, int w, int h)
        {
            Region region = null;
            object rv;
            if (msg != null && msg.TryGetValue("regions", out rv) && rv != null)
            {
                object[] arr = rv as object[];
                if (arr != null)
                {
                    foreach (object o in arr)
                    {
                        Dictionary<string, object> r = o as Dictionary<string, object>;
                        if (r == null) continue;
                        int x = GetInt(r, "x", 0);
                        int y = GetInt(r, "y", 0);
                        int rw = GetInt(r, "w", 0);
                        int rh = GetInt(r, "h", 0);
                        int rad = GetInt(r, "r", 16);
                        if (rw <= 0 || rh <= 0) continue;
                        using (GraphicsPath gp = RoundRectPath(x, y, rw, rh, rad))
                        {
                            if (region == null) region = new Region(gp);
                            else region.Union(gp);
                        }
                    }
                }
            }
            if (region == null) region = new Region(new Rectangle(0, 0, w, h));
            return region;
        }
    }

    internal sealed class GadgetInfo
    {
        public string Id;
        public string Folder;
        public string Name;
        public int Width;
        public int Height;
        public bool HasSettings;
        public string Native = "";
        public Dictionary<string, object> Json;
    }

    /* Configuração do BigClock (gadget nativo em janela em camadas com alfa). */
    internal sealed class ClockConfig
    {
        public string Font = "Segoe UI";
        public bool ShowSeconds = true;
        public bool ShowDate = true;
        public bool ShowYear = true;
        public bool Transparent = true;
        public string ColorHour = "#f4f8ff";
        public string ColorMin = "#f4f8ff";
        public string ColorSec = "#9fc0ff";
        public string ColorDate = "#a9c8f0";
        public int TransparencyPercent = 0; /* 0 = opaco; 100 = quase invisível */
        /* Tamanho em % da largura de referência 100% = 900 px (limite para ajustar a
           fonte). A janela é justa ao conteúdo desenhado: margem de apenas 1 px.
           Padrão inicial 70%. */
        public int ScalePercent = 70;
        public const int DefaultScalePercent = 70;
        public const int MinScalePercent = 15;
        public const int MaxScalePercent = 100;
        public const int BaseWidth = 900;

        public int ClampedScalePercent
        {
            get { return Math.Max(MinScalePercent, Math.Min(MaxScalePercent, ScalePercent)); }
        }
        public float Scale { get { return ClampedScalePercent / 100f; } }
        public bool HasDateLine { get { return ShowDate || ShowYear; } }
        public string EffectiveFont { get { return string.IsNullOrEmpty(Font) ? "Segoe UI" : Font; } }

        /* Tamanho exato da janela = caixa real do conteúdo (tinta + sombras) + 1 px de
           margem em cada lado. Calculado pelo mesmo layout usado no desenho. */
        private Size CalcWindowSize()
        {
            try
            {
                using (Bitmap bmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    ClockLayout L = ClockLayout.Build(this, g, StringFormat.GenericTypographic, DateTime.Now);
                    Size s = new Size(L.W, L.H);
                    L.DisposeFonts();
                    return s;
                }
            }
            catch (Exception)
            {
                return new Size(Math.Max(1, (int)Math.Round(300f * Scale)), Math.Max(1, (int)Math.Round(160f * Scale)));
            }
        }
        public int WindowWidth { get { return CalcWindowSize().Width; } }
        public int WindowHeight { get { return CalcWindowSize().Height; } }
    }

    /* Configuração do Novo Calendário (gadget nativo em janela em camadas). */
    internal sealed class CalendarConfig
    {
        public string Font = "Segoe UI";
        public int ScalePercent = 70;
        public bool ShowMonth = true;
        public bool ShowYear = true;
        public string ColorDay = "#a9c8f0";     /* número do dia (data) */
        public string ColorWeekday = "#f4f8ff"; /* dia da semana ativo (negrito) */
        public string ColorMonth = "#989eaa";   /* mês e ano */
        public int TransparencyPercent = 0;     /* 0 = opaco; 100 = quase invisível */

        public const int DefaultScalePercent = 70;
        public const int MinScalePercent = 15;
        public const int MaxScalePercent = 100;

        public int ClampedScalePercent
        {
            get { return Math.Max(MinScalePercent, Math.Min(MaxScalePercent, ScalePercent)); }
        }
        public float Scale { get { return ClampedScalePercent / 100f; } }
        public string EffectiveFont { get { return string.IsNullOrEmpty(Font) ? "Segoe UI" : Font; } }
    }

    /* Layout do BigClock: calcula posições e a caixa real (tinta + sombras) para a
       janela em camadas ficar justa ao conteúdo, com margem de 1 px. */
    internal sealed class ClockLayout
    {
        public static readonly string[] WeekdayNames = new string[] { "Domingo", "Segunda", "Terça", "Quarta", "Quinta", "Sexta", "Sábado" };
        public static readonly string[] MonthNames = new string[] { "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho", "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro" };
        public const float WindowMargin = 1f;

        public float K, ShX, ShY, ShDX, ShDY;
        public int Radius, W, H;
        public float Tx, Ty;
        public Color CH, CM, CS, CD;
        public string HH, MM, SS, DayStr, Weekday, MonthStr, YearStr, Colon = ":";
        public bool ShowSeconds, ShowDate, ShowYear;
        public Font Tf, Df, Mf, DfBig, Yf;
        public float DigitW, ColonW, TotalW, TimeX, TimeY;
        public float Cx0, Cx1, CxC1, Cx2, Cx3, CxC2, Cx4, Cx5;
        public float Line1Top, Line2Top, DayX, DayY, WdX, MoX, YearTx, YearTy;
        public RectangleF WdB, MoB, DayB, YrB;

        public void DisposeFonts()
        {
            DisposeFont(ref Tf);
            DisposeFont(ref Df);
            DisposeFont(ref Mf);
            DisposeFont(ref DfBig);
            DisposeFont(ref Yf);
        }

        private static void DisposeFont(ref Font f)
        {
            if (f != null)
            {
                try { f.Dispose(); } catch (Exception) { }
                f = null;
            }
        }

        public static float MeasureWidth(Graphics g, string text, Font font, StringFormat fmt)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            return g.MeasureString(text, font, 10000, fmt).Width;
        }

        /* Retângulo de tinta (glifos) do texto desenhado em (0,0) com DrawString + fmt. */
        public static RectangleF InkBounds(string text, Font font, StringFormat fmt)
        {
            try
            {
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddString(text, font.FontFamily, (int)font.Style, font.Size, new PointF(0f, 0f), fmt);
                    RectangleF b = gp.GetBounds();
                    if (b.Width > 0.01f && b.Height > 0.01f) return b;
                }
            }
            catch (Exception) { }
            return new RectangleF(0f, 0f, Math.Max(1f, font.Size * 0.55f * Math.Max(1, text.Length)), font.Size * 0.8f);
        }

        public static ClockLayout Build(ClockConfig cfg, Graphics g, StringFormat fmt, DateTime now)
        {
            ClockLayout L = new ClockLayout();
            float k = cfg.Scale;
            string fontName = cfg.EffectiveFont;
            L.K = k;
            L.ShowSeconds = cfg.ShowSeconds;
            L.ShowDate = cfg.ShowDate;
            L.ShowYear = cfg.ShowYear;
            L.ShX = 4.5f * k;
            L.ShY = 6f * k;
            L.ShDX = 3f * k;
            L.ShDY = 4f * k;
            L.Radius = Math.Max(3, (int)Math.Round(42f * k));
            L.CH = Util.ParseHexColor(cfg.ColorHour, Color.FromArgb(244, 248, 255));
            L.CM = Util.ParseHexColor(cfg.ColorMin, Color.FromArgb(244, 248, 255));
            L.CS = Util.ParseHexColor(cfg.ColorSec, Color.FromArgb(159, 192, 255));
            L.CD = Util.ParseHexColor(cfg.ColorDate, Color.FromArgb(169, 200, 240));
            L.HH = now.Hour.ToString("00");
            L.MM = now.Minute.ToString("00");
            L.SS = now.Second.ToString("00");
            L.DayStr = now.Day.ToString();
            L.Weekday = WeekdayNames[(int)now.DayOfWeek];
            L.MonthStr = MonthNames[now.Month - 1];
            L.YearStr = now.Year.ToString();

            /* Células fixas por dígito: largura total estável independente da hora. */
            int nDigits = cfg.ShowSeconds ? 6 : 4;
            int nColons = cfg.ShowSeconds ? 2 : 1;
            float fitMaxW = 870f * k;
            float size = Math.Max(6f, 198f * k);
            float minSize = Math.Max(5f, 48f * k);
            float sizeStep = Math.Max(0.5f, 6f * k);
            float digitW = 0f, colonW = 0f, totalW = 0f;
            Font tf = null;
            while (size >= minSize)
            {
                Font test = new Font(fontName, size, FontStyle.Regular, GraphicsUnit.Pixel);
                digitW = 0f;
                for (char ch = '0'; ch <= '9'; ch++)
                {
                    float dw = MeasureWidth(g, ch.ToString(), test, fmt);
                    if (dw > digitW) digitW = dw;
                }
                colonW = MeasureWidth(g, L.Colon, test, fmt);
                totalW = nDigits * digitW + nColons * colonW;
                if (tf != null) tf.Dispose();
                tf = test;
                if (totalW <= fitMaxW) break;
                size -= sizeStep;
            }
            if (tf == null)
            {
                tf = new Font(fontName, minSize, FontStyle.Regular, GraphicsUnit.Pixel);
                digitW = 0f;
                for (char ch = '0'; ch <= '9'; ch++)
                {
                    float dw = MeasureWidth(g, ch.ToString(), tf, fmt);
                    if (dw > digitW) digitW = dw;
                }
                colonW = MeasureWidth(g, L.Colon, tf, fmt);
                totalW = nDigits * digitW + nColons * colonW;
            }
            L.Tf = tf;
            L.DigitW = digitW;
            L.ColonW = colonW;
            L.TotalW = totalW;

            /* métricas reais de tinta do relógio (para a janela ficar justa) */
            RectangleF allInk = InkBounds("0123456789:", tf, fmt);
            float inkTopOff = allInk.Y;
            float inkBotOff = allInk.Y + allInk.Height;
            float digitMinL = float.MaxValue, digitMaxR = float.MinValue;
            for (char ch = '0'; ch <= '9'; ch++)
            {
                string ds = ch.ToString();
                float aw = MeasureWidth(g, ds, tf, fmt);
                float ox = (digitW - aw) / 2f;
                RectangleF db = InkBounds(ds, tf, fmt);
                float l = ox + db.X;
                float r = ox + db.X + db.Width;
                if (l < digitMinL) digitMinL = l;
                if (r > digitMaxR) digitMaxR = r;
            }

            float timeX = 0f;
            float timeY = -inkTopOff; /* topo da tinta do relógio em y = 0 */
            float timeInkTop = 0f;
            float timeInkBottom = timeY + inkBotOff;
            L.TimeX = timeX;
            L.TimeY = timeY;
            L.Cx0 = timeX;
            L.Cx1 = L.Cx0 + digitW;
            L.CxC1 = L.Cx0 + 2f * digitW;
            L.Cx2 = L.CxC1 + colonW;
            L.Cx3 = L.Cx2 + digitW;
            L.CxC2 = L.Cx3 + digitW;
            L.Cx4 = L.CxC2 + colonW;
            L.Cx5 = L.Cx4 + digitW;

            float timeInkLeft = timeX + digitMinL;
            float timeInkRight = timeX + totalW - digitW + digitMaxR;
            float minX = timeInkLeft;
            float maxX = timeInkRight + L.ShX;
            float maxY = timeInkBottom + L.ShY;

            float dateRight = timeInkRight;
            if (cfg.ShowDate || cfg.ShowYear)
            {
                float dSize = 40f * k, mSize = 23.8f * k;
                L.Df = new Font(fontName, dSize, FontStyle.Regular, GraphicsUnit.Pixel);
                L.Mf = new Font(fontName, mSize, FontStyle.Regular, GraphicsUnit.Pixel);
                float lineH = L.Df.GetHeight(g);
                float lineGap = 4f * k;
                float dateTopTarget = timeInkBottom + 10f * k;
                if (cfg.ShowDate)
                {
                    L.WdB = InkBounds(L.Weekday, L.Df, fmt);
                    L.MoB = InkBounds(L.MonthStr, L.Mf, fmt);
                    L.Line1Top = dateTopTarget - L.WdB.Y;
                    L.Line2Top = L.Line1Top + lineH + lineGap;
                    float midInkTop = Math.Min(L.Line1Top + L.WdB.Y, L.Line2Top + L.MoB.Y);
                    float midInkBottom = Math.Max(L.Line1Top + L.WdB.Y + L.WdB.Height, L.Line2Top + L.MoB.Y + L.MoB.Height);
                    float targetH = Math.Max(1f, midInkBottom - midInkTop);
                    RectangleF dayB0 = InkBounds(L.DayStr, L.Df, fmt);
                    float daySize = dSize * (targetH / Math.Max(0.01f, dayB0.Height));
                    try { L.DfBig = new Font(fontName, Math.Max(4f, daySize), FontStyle.Regular, GraphicsUnit.Pixel); }
                    catch (Exception) { L.DfBig = new Font(fontName, dSize, FontStyle.Regular, GraphicsUnit.Pixel); }
                    L.DayB = InkBounds(L.DayStr, L.DfBig, fmt);
                    float col1W = L.DayB.Width;
                    float col2W = Math.Max(L.WdB.Width, L.MoB.Width);
                    float col3W = 0f;
                    if (cfg.ShowYear)
                    {
                        RectangleF yrB0 = InkBounds(L.YearStr, L.Df, fmt);
                        float yearSize = dSize * (targetH / Math.Max(0.01f, yrB0.Width));
                        try { L.Yf = new Font(fontName, Math.Max(4f, yearSize), FontStyle.Regular, GraphicsUnit.Pixel); }
                        catch (Exception) { L.Yf = new Font(fontName, dSize, FontStyle.Regular, GraphicsUnit.Pixel); }
                        L.YrB = InkBounds(L.YearStr, L.Yf, fmt);
                        col3W = L.YrB.Height;
                    }
                    float gapDay = 26f * k, gapYear = 20f * k;
                    float totalBlock = col1W + gapDay + col2W + (cfg.ShowYear ? gapYear + col3W : 0f);
                    float left = dateRight - totalBlock;
                    float col1Left = left;
                    float col2Left = col1Left + col1W + gapDay;
                    float col3Left = col2Left + col2W + gapYear;
                    L.DayX = col1Left - L.DayB.X;
                    L.DayY = midInkTop - L.DayB.Y + (targetH - L.DayB.Height) / 2f;
                    L.WdX = col2Left - L.WdB.X;
                    L.MoX = col2Left - L.MoB.X;
                    if (cfg.ShowYear)
                    {
                        L.YearTx = col3Left - L.YrB.Y;
                        L.YearTy = midInkTop + targetH + L.YrB.X;
                    }
                    minX = Math.Min(minX, col1Left);
                    maxX = Math.Max(maxX, dateRight + L.ShDX);
                    maxY = Math.Max(maxY, midInkBottom + L.ShDY);
                }
                else
                {
                    float targetH = lineH;
                    RectangleF yrB0 = InkBounds(L.YearStr, L.Df, fmt);
                    float yearSize = dSize * (targetH / Math.Max(0.01f, yrB0.Width));
                    try { L.Yf = new Font(fontName, Math.Max(4f, yearSize), FontStyle.Regular, GraphicsUnit.Pixel); }
                    catch (Exception) { L.Yf = new Font(fontName, dSize, FontStyle.Regular, GraphicsUnit.Pixel); }
                    L.YrB = InkBounds(L.YearStr, L.Yf, fmt);
                    float top = dateTopTarget;
                    float yearX = dateRight - L.YrB.Height;
                    L.YearTx = yearX - L.YrB.Y;
                    L.YearTy = top + targetH + L.YrB.X;
                    minX = Math.Min(minX, yearX);
                    maxX = Math.Max(maxX, dateRight + L.ShDX);
                    maxY = Math.Max(maxY, top + targetH + L.ShDY);
                }
            }

            float margin = WindowMargin;
            L.Tx = margin - minX;
            L.Ty = margin - timeInkTop;
            L.W = Math.Max(1, (int)Math.Ceiling((maxX - minX) + 2f * margin));
            L.H = Math.Max(1, (int)Math.Ceiling((maxY - timeInkTop) + 2f * margin));
            return L;
        }
    }

    /* Base comum das janelas de gadget (WebView2 ou nativa). */
    internal abstract class GadgetWindowBase : Form
    {
        protected readonly SidebarApp App;
        protected readonly GadgetInfo Info;
        protected GadgetWindowBase(SidebarApp app, GadgetInfo info)
        {
            App = app;
            Info = info;
        }
        public string GadgetId { get { return Info.Id; } }
        public abstract void Reload();
        public virtual void NotifySettingsClosed(string action) { }
        public virtual void AllowClose() { }
        public virtual void SyncTopMost() { }
    }

    /* Janela de configurações de um gadget: carrega settings.html num WebView2
       e dispara System.Gadget.onSettingsClosing ao clicar OK/Cancelar. */
    internal sealed class SettingsForm : Form
    {
        private readonly CoreWebView2Environment _env;
        private readonly string _url;
        private readonly string _gadgetId;
        private readonly string _baseDir;
        private readonly string _shimJs;
        private readonly Action<string> _onClosed;
        private WebView2 _web;
        private bool _fired;

        public SettingsForm(CoreWebView2Environment env, string url, string gadgetId, string title, string baseDir, string shimJs, Action<string> onClosed)
        {
            _env = env;
            _url = url;
            _gadgetId = gadgetId;
            _baseDir = baseDir;
            _shimJs = shimJs;
            _onClosed = onClosed;

            Text = title;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(360, 560);
            BackColor = Color.FromArgb(13, 20, 34);
            Font = new Font("Segoe UI", 9f);

            Panel bar = new Panel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 48;
            bar.BackColor = Color.FromArgb(17, 26, 43);
            bar.Width = ClientSize.Width;

            Button ok = new Button();
            ok.Text = "OK";
            ok.Width = 92;
            ok.Height = 30;
            ok.Location = new Point(bar.Width - 10 - 92 - 8 - 92, 9);
            ok.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            ok.BackColor = Color.FromArgb(59, 130, 246);
            ok.ForeColor = Color.White;
            ok.FlatStyle = FlatStyle.Flat;
            ok.FlatAppearance.BorderSize = 0;
            ok.Click += OnOkClick;

            Button cancel = new Button();
            cancel.Text = "Cancelar";
            cancel.Width = 92;
            cancel.Height = 30;
            cancel.Location = new Point(bar.Width - 10 - 92, 9);
            cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            cancel.BackColor = Color.FromArgb(51, 65, 85);
            cancel.ForeColor = Color.White;
            cancel.FlatStyle = FlatStyle.Flat;
            cancel.FlatAppearance.BorderSize = 0;
            cancel.Click += OnCancelClick;

            bar.Controls.Add(ok);
            bar.Controls.Add(cancel);

            _web = new WebView2();
            _web.Dock = DockStyle.Fill;
            _web.DefaultBackgroundColor = Color.FromArgb(13, 20, 34);

            Controls.Add(_web);
            Controls.Add(bar);

            Load += OnLoadAsync;
            FormClosed += delegate
            {
                if (!_fired)
                {
                    _fired = true;
                    if (_onClosed != null) _onClosed("cancel");
                }
            };
        }

        private async void OnLoadAsync(object sender, EventArgs e)
        {
            try
            {
                await _web.EnsureCoreWebView2Async(_env);
                CoreWebView2 core = _web.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreDevToolsEnabled = true;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.SetVirtualHostNameToFolderMapping("app.local", _baseDir, CoreWebView2HostResourceAccessKind.Allow);
                if (!string.IsNullOrEmpty(_shimJs))
                    await core.AddScriptToExecuteOnDocumentCreatedAsync(_shimJs);
                core.Navigate(_url);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Falha ao abrir as configurações: " + ex.Message, "Sidebar 2026");
            }
        }

        private void OnOkClick(object sender, EventArgs e) { CloseWith("commit"); }
        private void OnCancelClick(object sender, EventArgs e) { CloseWith("cancel"); }

        private async void CloseWith(string action)
        {
            if (_fired) return;
            _fired = true;
            try
            {
                if (_web != null && _web.CoreWebView2 != null)
                {
                    string script =
                        "(function(){var g=window.System&&window.System.Gadget;" +
                        "if(g&&typeof g.onSettingsClosing==='function'){" +
                        "try{g.onSettingsClosing({closeAction:'" + action + "',Action:{commit:'commit',cancel:'cancel'},cancel:false});}catch(e){}" +
                        "}return 'ok';})()";
                    await _web.CoreWebView2.ExecuteScriptAsync(script);
                    /* dá tempo de o localStorage sincronizar entre os WebViews antes de avisar o gadget */
                    await Task.Delay(150);
                }
            }
            catch (Exception) { }
            if (_onClosed != null) _onClosed(action);
            Close();
        }
    }

    /* Tela de gerenciamento: lista os gadgets instalados e permite ativar/desativar,
       recarregar, abrir opções e mostrar o Sidebar. */
    internal sealed class ManagerForm : Form
    {
        private readonly SidebarApp _app;
        private readonly CoreWebView2Environment _env;
        private readonly string _baseDir;
        private WebView2 _web;

        public ManagerForm(SidebarApp app, CoreWebView2Environment env, string baseDir)
        {
            _app = app;
            _env = env;
            _baseDir = baseDir;
            Text = "Sidebar 2026 — Gerenciador de gadgets";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(760, 462);
            MinimumSize = new Size(640, 360);
            BackColor = Color.FromArgb(11, 18, 32);
            ShowInTaskbar = true;
            try
            {
                string ico = Path.Combine(baseDir, "app.ico");
                if (File.Exists(ico)) Icon = new Icon(ico);
            }
            catch (Exception) { }

            _web = new WebView2();
            _web.Dock = DockStyle.Fill;
            _web.DefaultBackgroundColor = Color.FromArgb(11, 18, 32);
            Controls.Add(_web);

            Load += OnLoadAsync;
        }

        private async void OnLoadAsync(object sender, EventArgs e)
        {
            try
            {
                await _web.EnsureCoreWebView2Async(_env);
                CoreWebView2 core = _web.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreDevToolsEnabled = true;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.SetVirtualHostNameToFolderMapping("app.local", _baseDir, CoreWebView2HostResourceAccessKind.Allow);
                core.WebMessageReceived += OnWebMessageReceived;
                core.Navigate("https://app.local/ui/manager.html");
            }
            catch (Exception ex)
            {
                _app.Log("ManagerForm load EX: " + ex.Message);
            }
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                Dictionary<string, object> msg = _app.FromJson(e.WebMessageAsJson);
                if (msg == null) return;
                string type = Util.GetStr(msg, "type", "");
                switch (type)
                {
                    case "managerList":
                        SendState();
                        break;
                    case "managerSetActive":
                        string id = Util.GetStr(msg, "id", "");
                        bool active = Util.GetBool(msg, "active", false);
                        if (active) _app.ShowGadget(id); else _app.HideGadget(id);
                        SendState();
                        break;
                    case "managerReload":
                        _app.ReloadGadget(Util.GetStr(msg, "id", ""));
                        break;
                    case "managerOpenSettings":
                        _app.OpenSettings(Util.GetStr(msg, "id", ""), "");
                        break;
                    case "managerShowAll":
                        _app.ShowSidebar();
                        SendState();
                        break;
                    case "managerOpenFolder":
                        _app.OpenGadgetsFolder();
                        break;
                    case "managerSetTopMost":
                        _app.SetTopMost(Util.GetBool(msg, "value", true));
                        SendState();
                        break;
                    case "managerClose":
                        Close();
                        break;
                }
            }
            catch (Exception) { }
        }

        public void SendState()
        {
            try
            {
                if (_web == null || _web.CoreWebView2 == null) return;
                Dictionary<string, object> s = _app.BuildManagerState();
                s["type"] = "managerState";
                _web.CoreWebView2.PostWebMessageAsJson(_app.ToJson(s));
            }
            catch (Exception) { }
        }
    }

    /* Interface comum aos gadgets nativos em janela em camadas (BigClock, Calendário). */
    internal interface INativeGadget
    {
        void BeginDragFromCursor();
        void UpdateDrag();
        void EndDrag();
        void Reload();
        void OpenOptions();
        void CloseFromToolbar();
    }

    /* BigClock nativo: janela em camadas (UpdateLayeredWindow) com alfa por pixel —
       apenas os textos/números aparecem sobre o desktop (transparência real). */
    internal sealed class ClockForm : GadgetWindowBase, INativeGadget
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }
        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE { public int cx; public int cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLENDFUNCTION { public byte BlendOp; public byte BlendFlags; public byte SourceConstantAlpha; public byte AlphaFormat; }

        [DllImport("user32.dll")]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        private readonly SidebarApp _app;
        private readonly GadgetInfo _info;
        private readonly ClockToolbar _toolbar;
        private readonly System.Windows.Forms.Timer _hoverTimer;
        private readonly System.Windows.Forms.Timer _clockTimer;
        private bool _allowClose = false;
        private bool _toolbarShown = false;
        private bool _dragging = false;
        private Point _dragStartCursor;
        private Point _dragStartLoc;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00080000; /* WS_EX_LAYERED */
                return cp;
            }
        }

        public ClockForm(SidebarApp app, GadgetInfo info, Point location, bool topMost)
            : base(app, info)
        {
            _app = app;
            _info = info;
            Text = "Sidebar 2026 - " + info.Name;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = location;
            TopMost = topMost;
            DoubleBuffered = true;
            try
            {
                string ico = Path.Combine(app.BaseDir, "app.ico");
                if (File.Exists(ico)) Icon = new Icon(ico);
            }
            catch (Exception) { }

            Size = ClockSize();

            _toolbar = new ClockToolbar(this, "BigClock", true);
            _hoverTimer = new System.Windows.Forms.Timer();
            _hoverTimer.Interval = 30;
            _hoverTimer.Tick += delegate { HoverTick(); };
            _clockTimer = new System.Windows.Forms.Timer();
            _clockTimer.Interval = 200;
            _clockTimer.Tick += delegate { Redraw(); };

            VisibleChanged += delegate
            {
                if (Visible)
                {
                    _hoverTimer.Start();
                    _clockTimer.Start();
                    ApplyConfig();
                }
                else
                {
                    _hoverTimer.Stop();
                    _clockTimer.Stop();
                    _toolbarShown = false;
                    _toolbar.Hide();
                }
            };
            HandleCreated += delegate { Redraw(); };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!_allowClose)
                {
                    e.Cancel = true;
                    _app.SavePosition(_info.Id, Location);
                    Hide();
                }
                else
                {
                    _hoverTimer.Stop();
                    _clockTimer.Stop();
                    _toolbar.AllowClose();
                    _toolbar.Close();
                }
            };
        }

        public override void AllowClose() { _allowClose = true; }
        public override void Reload() { Redraw(); }
        public override void NotifySettingsClosed(string action) { }

        public override void SyncTopMost()
        {
            try { _toolbar.TopMost = TopMost; } catch (Exception) { }
        }

        private ClockConfig Cfg { get { return _app.GetClockConfig(); } }

        private bool NeedDateHeight()
        {
            ClockConfig c = Cfg;
            return c.ShowDate || c.ShowYear;
        }

        private Size ClockSize()
        {
            ClockConfig c = Cfg;
            return new Size(c.WindowWidth, c.WindowHeight);
        }

        public void ApplyConfig()
        {
            Size target = ClockSize();
            if (Size != target) Size = target;
            KeepOnScreen();
            Redraw();
            if (_toolbarShown) PositionToolbar();
        }

        /* Garante que o relógio continue visível ao mudar o tamanho. */
        private void KeepOnScreen()
        {
            try
            {
                Rectangle wa = Screen.FromPoint(new Point(Left + Width / 2, Top + Height / 2)).WorkingArea;
                int nx = Left, ny = Top;
                /* reserva 1px de vão + largura da barra à direita do relógio */
                int rightReserve = _toolbar.Width + 1;
                if (nx + Width + rightReserve > wa.Right) nx = wa.Right - Width - rightReserve;
                if (ny + Height > wa.Bottom) ny = wa.Bottom - Height;
                if (nx < wa.Left) nx = wa.Left;
                if (ny < wa.Top) ny = wa.Top;
                if (nx != Left || ny != Top) Location = new Point(nx, ny);
            }
            catch (Exception) { }
        }

        public void OpenOptions() { _app.OpenSettings(_info.Id, ""); }
        public void CloseFromToolbar() { _app.HideGadget(_info.Id); }

        internal Point GetToolbarLocation()
        {
            /* barra à direita do relógio, com 1px de vão; se não couber na tela, vai para a esquerda */
            Rectangle wa = Screen.FromPoint(new Point(Left + Width / 2, Top + Height / 2)).WorkingArea;
            int x = Right + 1;
            if (x + _toolbar.Width > wa.Right) x = Left - _toolbar.Width - 1;
            return new Point(x, Top);
        }

        private void PositionToolbar()
        {
            try { _toolbar.Location = GetToolbarLocation(); } catch (Exception) { }
        }

        private void ShowToolbar()
        {
            _toolbar.TopMost = TopMost;
            PositionToolbar();
            if (!_toolbar.Visible) _toolbar.Show();
            try { _toolbar.BringToFront(); } catch (Exception) { }
        }

        private void HoverTick()
        {
            if (!Visible) return;
            POINT p;
            if (!GetCursorPos(out p)) return;
            Point pt = new Point(p.X, p.Y);
            bool over = new Rectangle(Location, Size).Contains(pt);
            if (!over && _toolbar.Visible)
            {
                if (new Rectangle(_toolbar.Location, _toolbar.Size).Contains(pt)) over = true;
                else if (_toolbar.Left >= Left)
                {
                    int gapW = _toolbar.Left - Right; /* vão de 1px à direita */
                    if (gapW > 0)
                    {
                        Rectangle gap = new Rectangle(Right, _toolbar.Top, gapW, _toolbar.Height);
                        if (gap.Contains(pt)) over = true;
                    }
                }
                else
                {
                    int gapW = Left - _toolbar.Right;
                    if (gapW > 0)
                    {
                        Rectangle gap = new Rectangle(_toolbar.Right, _toolbar.Top, gapW, _toolbar.Height);
                        if (gap.Contains(pt)) over = true;
                    }
                }
            }
            if (over)
            {
                if (!_toolbarShown || !_toolbar.Visible)
                {
                    _toolbarShown = true;
                    ShowToolbar();
                }
            }
            else if (_toolbarShown)
            {
                _toolbarShown = false;
                _toolbar.Hide();
            }
        }

        /* ---------- arrastar (pelos números ou pelo botão da barra) ---------- */
        public void BeginDragFromCursor()
        {
            _dragStartCursor = Cursor.Position;
            _dragStartLoc = Location;
            _dragging = true;
        }

        public void UpdateDrag()
        {
            if (!_dragging) return;
            Point p = Cursor.Position;
            Location = new Point(_dragStartLoc.X + (p.X - _dragStartCursor.X), _dragStartLoc.Y + (p.Y - _dragStartCursor.Y));
            if (_toolbar.Visible) PositionToolbar();
        }

        public void EndDrag()
        {
            if (!_dragging) return;
            _dragging = false;
            _app.SavePosition(_info.Id, Location);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                _app.ShowGadgetMenu(this, _info);
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                BeginDragFromCursor();
                try { Capture = true; } catch (Exception) { }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            UpdateDrag();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging)
            {
                EndDrag();
                try { Capture = false; } catch (Exception) { }
            }
        }

        /* ---------- desenho com alfa por pixel ---------- */
        private static string BuildDateText(DateTime now, ClockConfig cfg)
        {
            string text = "";
            try
            {
                CultureInfo ci = CultureInfo.GetCultureInfo("pt-BR");
                if (cfg.ShowDate) text = now.ToString("dddd, d 'de' MMMM", ci);
            }
            catch (Exception)
            {
                if (cfg.ShowDate) text = now.Day.ToString("00") + "/" + now.Month.ToString("00");
            }
            if (text.Length > 0) text = char.ToUpper(text[0]).ToString() + text.Substring(1);
            if (cfg.ShowYear) text += (text.Length > 0 ? " de " : "") + now.Year.ToString();
            return text;
        }

        /* desenha um caractere centralizado na sua célula fixa (evita deslocamentos) */
        private static void DrawTimeCell(Graphics g, Font font, StringFormat fmt, string ch, float cellX, float y, float cellW, Brush brush, float dx, float dy)
        {
            float aw = ClockLayout.MeasureWidth(g, ch, font, fmt);
            float px = cellX + (cellW - aw) / 2f;
            g.DrawString(ch, font, brush, px + dx, y + dy, fmt);
        }

        private void Redraw()
        {
            if (!IsHandleCreated) return;
            ClockLayout L = null;
            try
            {
                ClockConfig cfg = Cfg;
                DateTime now = DateTime.Now;
                StringFormat fmt = StringFormat.GenericTypographic;
                using (Bitmap measureBmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb))
                using (Graphics mg = Graphics.FromImage(measureBmp))
                {
                    L = ClockLayout.Build(cfg, mg, fmt, now);
                }
                int W = L.W, H = L.H;
                if (Width != W || Height != H) Size = new Size(W, H);

                using (Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.Clear(Color.Transparent);
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.TextRenderingHint = TextRenderingHint.AntiAlias;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                        if (!cfg.Transparent)
                        {
                            int rad = Math.Max(2, Math.Min(L.Radius, Math.Min(W, H) / 3));
                            using (GraphicsPath gp = Util.RoundRectPath(0, 0, W, H, rad))
                            using (SolidBrush back = new SolidBrush(Color.FromArgb(255, 7, 13, 18)))
                                g.FillPath(back, gp);
                        }

                        /* traduz o conteúdo para ficar com 1 px de margem nas bordas */
                        g.TranslateTransform(L.Tx, L.Ty);

                        using (SolidBrush shadow = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                        using (SolidBrush bH = new SolidBrush(L.CH))
                        using (SolidBrush bM = new SolidBrush(L.CM))
                        using (SolidBrush bS = new SolidBrush(L.CS))
                        using (SolidBrush bd = new SolidBrush(L.CD))
                        {
                            /* relógio: sombra + texto colorido em células fixas */
                            DrawTimeCell(g, L.Tf, fmt, L.HH.Substring(0, 1), L.Cx0, L.TimeY, L.DigitW, shadow, L.ShX, L.ShY);
                            DrawTimeCell(g, L.Tf, fmt, L.HH.Substring(1, 1), L.Cx1, L.TimeY, L.DigitW, shadow, L.ShX, L.ShY);
                            DrawTimeCell(g, L.Tf, fmt, L.Colon, L.CxC1, L.TimeY, L.ColonW, shadow, L.ShX, L.ShY);
                            DrawTimeCell(g, L.Tf, fmt, L.MM.Substring(0, 1), L.Cx2, L.TimeY, L.DigitW, shadow, L.ShX, L.ShY);
                            DrawTimeCell(g, L.Tf, fmt, L.MM.Substring(1, 1), L.Cx3, L.TimeY, L.DigitW, shadow, L.ShX, L.ShY);
                            if (L.ShowSeconds)
                            {
                                DrawTimeCell(g, L.Tf, fmt, L.Colon, L.CxC2, L.TimeY, L.ColonW, shadow, L.ShX, L.ShY);
                                DrawTimeCell(g, L.Tf, fmt, L.SS.Substring(0, 1), L.Cx4, L.TimeY, L.DigitW, shadow, L.ShX, L.ShY);
                                DrawTimeCell(g, L.Tf, fmt, L.SS.Substring(1, 1), L.Cx5, L.TimeY, L.DigitW, shadow, L.ShX, L.ShY);
                            }
                            DrawTimeCell(g, L.Tf, fmt, L.HH.Substring(0, 1), L.Cx0, L.TimeY, L.DigitW, bH, 0f, 0f);
                            DrawTimeCell(g, L.Tf, fmt, L.HH.Substring(1, 1), L.Cx1, L.TimeY, L.DigitW, bH, 0f, 0f);
                            DrawTimeCell(g, L.Tf, fmt, L.Colon, L.CxC1, L.TimeY, L.ColonW, bH, 0f, 0f);
                            DrawTimeCell(g, L.Tf, fmt, L.MM.Substring(0, 1), L.Cx2, L.TimeY, L.DigitW, bM, 0f, 0f);
                            DrawTimeCell(g, L.Tf, fmt, L.MM.Substring(1, 1), L.Cx3, L.TimeY, L.DigitW, bM, 0f, 0f);
                            if (L.ShowSeconds)
                            {
                                DrawTimeCell(g, L.Tf, fmt, L.Colon, L.CxC2, L.TimeY, L.ColonW, bM, 0f, 0f);
                                DrawTimeCell(g, L.Tf, fmt, L.SS.Substring(0, 1), L.Cx4, L.TimeY, L.DigitW, bS, 0f, 0f);
                                DrawTimeCell(g, L.Tf, fmt, L.SS.Substring(1, 1), L.Cx5, L.TimeY, L.DigitW, bS, 0f, 0f);
                            }

                            if (L.ShowDate)
                            {
                                /* sombras da data */
                                g.DrawString(L.DayStr, L.DfBig, shadow, L.DayX + L.ShDX, L.DayY + L.ShDY, fmt);
                                g.DrawString(L.Weekday, L.Df, shadow, L.WdX + L.ShDX, L.Line1Top + L.ShDY, fmt);
                                g.DrawString(L.MonthStr, L.Mf, shadow, L.MoX + L.ShDX, L.Line2Top + L.ShDY, fmt);
                                if (L.ShowYear)
                                {
                                    GraphicsState stS = g.Save();
                                    g.TranslateTransform(L.YearTx + L.ShDX, L.YearTy + L.ShDY);
                                    g.RotateTransform(-90f);
                                    g.DrawString(L.YearStr, L.Yf, shadow, 0f, 0f, fmt);
                                    g.Restore(stS);
                                }
                                /* texto da data */
                                g.DrawString(L.DayStr, L.DfBig, bd, L.DayX, L.DayY, fmt);
                                g.DrawString(L.Weekday, L.Df, bd, L.WdX, L.Line1Top, fmt);
                                g.DrawString(L.MonthStr, L.Mf, bd, L.MoX, L.Line2Top, fmt);
                                if (L.ShowYear)
                                {
                                    GraphicsState stM = g.Save();
                                    g.TranslateTransform(L.YearTx, L.YearTy);
                                    g.RotateTransform(-90f);
                                    g.DrawString(L.YearStr, L.Yf, bd, 0f, 0f, fmt);
                                    g.Restore(stM);
                                }
                            }
                            else if (L.ShowYear)
                            {
                                GraphicsState stS = g.Save();
                                g.TranslateTransform(L.YearTx + L.ShDX, L.YearTy + L.ShDY);
                                g.RotateTransform(-90f);
                                g.DrawString(L.YearStr, L.Yf, shadow, 0f, 0f, fmt);
                                g.Restore(stS);
                                GraphicsState stM = g.Save();
                                g.TranslateTransform(L.YearTx, L.YearTy);
                                g.RotateTransform(-90f);
                                g.DrawString(L.YearStr, L.Yf, bd, 0f, 0f, fmt);
                                g.Restore(stM);
                            }
                        }
                    }
                    PushLayered(bmp, W, H, Cfg.TransparencyPercent);
                }
            }
            catch (Exception ex) { _app.Log("ClockForm Redraw EX: " + ex.Message); }
            finally
            {
                if (L != null) L.DisposeFonts();
            }
        }

        private void PushLayered(Bitmap bmp, int w, int h, int transparencyPct)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;
            try
            {
                hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
                oldBitmap = SelectObject(memDc, hBitmap);
                POINT dst = new POINT();
                dst.X = Left;
                dst.Y = Top;
                SIZE size = new SIZE();
                size.cx = w;
                size.cy = h;
                POINT src = new POINT();
                src.X = 0;
                src.Y = 0;
                BLENDFUNCTION blend = new BLENDFUNCTION();
                blend.BlendOp = 0;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = (byte)AlphaFromTransparency(transparencyPct);
                blend.AlphaFormat = 1; /* AC_SRC_ALPHA */
                UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
            }
            finally
            {
                if (oldBitmap != IntPtr.Zero) SelectObject(memDc, oldBitmap);
                if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
                DeleteDC(memDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        /* 0% = 255 (opaco); 100% = 1 (quase invisível, mas ainda clicável) */
        internal static int AlphaFromTransparency(int transparencyPct)
        {
            int t = Math.Max(0, Math.Min(100, transparencyPct));
            int a = 255 - (int)Math.Round(255.0 * t / 100.0);
            if (a < 1) a = 1;
            if (a > 255) a = 255;
            return a;
        }
    }

    /* Barra de menu flutuante dos gadgets nativos (BigClock, Novo Calendário). */
    internal sealed class ClockToolbar : Form
    {
        private readonly INativeGadget _owner;
        private readonly ToolTip _tips = new ToolTip();
        private bool _allowClose = false;

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080 | 0x08000000; /* WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE */
                return cp;
            }
        }

        public ClockToolbar(INativeGadget owner, string title, bool showSettings)
        {
            _owner = owner;
            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            int buttonCount = showSettings ? 4 : 3;
            int barH = 4 + buttonCount * 24;
            Size = new Size(28, barH);
            BackColor = Color.FromArgb(8, 14, 26);
            DoubleBuffered = true;
            try
            {
                using (GraphicsPath gp = Util.RoundRectPath(0, 0, 28, barH, 9))
                {
                    Region old = Region;
                    Region = new Region(gp);
                    if (old != null) old.Dispose();
                }
            }
            catch (Exception) { }

            int y = 3;
            Button bm = MakeButton("\u283F", "Segure e arraste para mover (ou arraste pelo gadget)", 3, y, Color.FromArgb(207, 224, 255)); y += 24;
            Button bo = null;
            if (showSettings)
            {
                bo = MakeButton("\u2699", "Opções do gadget", 3, y, Color.FromArgb(255, 210, 122)); y += 24;
            }
            Button br = MakeButton("\u21BB", "Atualizar", 3, y, Color.FromArgb(207, 224, 255)); y += 24;
            Button bc = MakeButton("\u2715", "Fechar gadget (reativar em Bandeja → Gadgets)", 3, y, Color.FromArgb(207, 224, 255));

            bm.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    try { bm.Capture = true; } catch (Exception) { }
                    _owner.BeginDragFromCursor();
                }
            };
            bm.MouseMove += delegate(object s, MouseEventArgs e) { _owner.UpdateDrag(); };
            bm.MouseUp += delegate(object s, MouseEventArgs e)
            {
                _owner.EndDrag();
                try { bm.Capture = false; } catch (Exception) { }
            };
            if (bo != null) bo.Click += delegate { _owner.OpenOptions(); };
            br.Click += delegate { _owner.Reload(); };
            bc.Click += delegate { _owner.CloseFromToolbar(); };

            Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(48, 74, 126), 1f))
                using (GraphicsPath gp = Util.RoundRectPath(1, 1, Width - 2, Height - 2, 8))
                    e.Graphics.DrawPath(p, gp);
            };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!_allowClose) { e.Cancel = true; Hide(); }
            };
        }

        public void AllowClose() { _allowClose = true; }

        private Button MakeButton(string text, string tip, int x, int y, Color color)
        {
            Button b = new Button();
            b.Text = text;
            b.Font = new Font("Segoe UI Symbol", 8.5f);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(45, 80, 160);
            b.BackColor = Color.FromArgb(8, 14, 26);
            b.ForeColor = color;
            b.TabStop = false;
            b.Size = new Size(22, 22);
            b.Location = new Point(x, y);
            b.Cursor = Cursors.Hand;
            Controls.Add(b);
            try { _tips.SetToolTip(b, tip); } catch (Exception) { }
            return b;
        }
    }

    /* Layout do Novo Calendário: bloco de data do BigClock (sem a hora) +
       lista dos dias da semana; o dia atual fica em tamanho cheio e os demais
       com 50% da largura (fonte 50% menor). */
    internal sealed class CalendarLayout
    {
        public static readonly string[] WeekOrder = new string[] { "Segunda", "Terça", "Quarta", "Quinta", "Sexta", "Sábado", "Domingo" };
        public const float WindowMargin = 1f;

        public float K, ShDX, ShDY;
        public int Radius, W, H, ActiveIndex;
        public float Tx, Ty;
        public Color CH, CD, CInactive, CLight;
        public bool ShowMonth, ShowYear;
        public string DayStr, MonthStr, YearStr;
        public Font Df, Mf, DfBig, Yf, DfSmall, DfActive;
        public float DayX, DayY, MoX, MoY, YearTx, YearTy;
        public RectangleF DayB, YrB, MoB;
        public float[] RowX = new float[7];
        public float[] RowY = new float[7];
        public float[] RowW = new float[7];
        public bool[] RowActive = new bool[7];

        public void DisposeFonts()
        {
            DisposeFont(ref Df);
            DisposeFont(ref Mf);
            DisposeFont(ref DfBig);
            DisposeFont(ref Yf);
            DisposeFont(ref DfSmall);
            DisposeFont(ref DfActive);
        }

        private static void DisposeFont(ref Font f)
        {
            if (f != null)
            {
                try { f.Dispose(); } catch (Exception) { }
                f = null;
            }
        }

        /* Bloco de data do BigClock (sem a hora):
             coluna 1: dia grande (ex.: 14) e, abaixo, o mês (opcional)
             coluna 2: dias da semana em lista (Segunda..Domingo; ativo em negrito/tamanho
                       cheio; inativos com 50% da largura)
             coluna 3: ano girado 90° anti-horário (opcional) */
        public static CalendarLayout Build(CalendarConfig cfg, Graphics g, StringFormat fmt, DateTime now)
        {
            CalendarLayout L = new CalendarLayout();
            float k = cfg.Scale;
            string fontName = cfg.EffectiveFont;
            L.K = k;
            L.ShDX = 3f * k;
            L.ShDY = 4f * k;
            L.Radius = Math.Max(3, (int)Math.Round(42f * k));
            L.ShowMonth = cfg.ShowMonth;
            L.ShowYear = cfg.ShowYear;
            L.CH = Util.ParseHexColor(cfg.ColorWeekday, Color.FromArgb(244, 248, 255));
            L.CD = Util.ParseHexColor(cfg.ColorDay, Color.FromArgb(169, 200, 240));
            L.CInactive = Color.FromArgb(96, 102, 114); /* cinza fixo dos dias não ativos */
            L.CLight = Util.ParseHexColor(cfg.ColorMonth, Color.FromArgb(152, 158, 170));
            L.DayStr = now.Day.ToString();
            L.MonthStr = ClockLayout.MonthNames[now.Month - 1];
            L.YearStr = now.Year.ToString();

            L.Df = new Font(fontName, 40f * k, FontStyle.Regular, GraphicsUnit.Pixel);
            L.DfSmall = new Font(fontName, 20f * k, FontStyle.Regular, GraphicsUnit.Pixel);
            L.DfActive = new Font(fontName, 40f * k, FontStyle.Bold, GraphicsUnit.Pixel);

            int active = ((int)now.DayOfWeek + 6) % 7; /* Monday=0 .. Sunday=6 */
            L.ActiveIndex = active;

            float weekGap = 5f * k;
            float cursorY = 0f;
            float col2W = 0f;
            for (int i = 0; i < 7; i++)
            {
                bool isAct = (i == active);
                Font f = isAct ? L.DfActive : L.DfSmall;
                string nm = WeekOrder[i];
                RectangleF ib = ClockLayout.InkBounds(nm, f, fmt);
                L.RowActive[i] = isAct;
                L.RowW[i] = ib.Width;
                L.RowY[i] = cursorY - ib.Y;
                L.RowX[i] = -ib.X; /* relativo à coluna 2 (recebe col2Left abaixo) */
                cursorY += ib.Height + weekGap;
                if (ib.Width > col2W) col2W = ib.Width;
            }
            cursorY -= weekGap;
            float targetH = Math.Max(1f, cursorY);

            /* data (dia grande): 70% da altura da coluna, alinhada a 10% do topo */
            RectangleF dayB0 = ClockLayout.InkBounds(L.DayStr, L.Df, fmt);
            float dayTargetH = 0.70f * targetH;
            float daySize = 40f * k * (dayTargetH / Math.Max(0.01f, dayB0.Height));
            try { L.DfBig = new Font(fontName, Math.Max(4f, daySize), FontStyle.Regular, GraphicsUnit.Pixel); }
            catch (Exception) { L.DfBig = new Font(fontName, 40f * k, FontStyle.Regular, GraphicsUnit.Pixel); }
            L.DayB = ClockLayout.InkBounds(L.DayStr, L.DfBig, fmt);
            float dayInkTop = 0.10f * targetH;
            float dayInkBottom = dayInkTop + L.DayB.Height;

            /* mês (opcional): logo abaixo da data, com a largura dos 2 caracteres do dia */
            float monthTop = 0f;
            float monthBottom = 0f;
            if (cfg.ShowMonth)
            {
                RectangleF moBase = ClockLayout.InkBounds(L.MonthStr, L.Df, fmt);
                float monthSize = 40f * k * (L.DayB.Width / Math.Max(0.01f, moBase.Width));
                try { L.Mf = new Font(fontName, Math.Max(4f, monthSize), FontStyle.Regular, GraphicsUnit.Pixel); }
                catch (Exception) { L.Mf = new Font(fontName, 40f * k, FontStyle.Regular, GraphicsUnit.Pixel); }
                L.MoB = ClockLayout.InkBounds(L.MonthStr, L.Mf, fmt);
                float monthGap = 4f * k;
                monthTop = dayInkBottom + monthGap;
                monthBottom = monthTop + L.MoB.Height;
            }

            /* ano girado (opcional): 50% da altura da coluna, alinhado ao topo com 6 px */
            if (cfg.ShowYear)
            {
                RectangleF yrB0 = ClockLayout.InkBounds(L.YearStr, L.Df, fmt);
                float yearTargetH = 0.50f * targetH;
                float yearSize = 40f * k * (yearTargetH / Math.Max(0.01f, yrB0.Width));
                try { L.Yf = new Font(fontName, Math.Max(4f, yearSize), FontStyle.Regular, GraphicsUnit.Pixel); }
                catch (Exception) { L.Yf = new Font(fontName, 40f * k, FontStyle.Regular, GraphicsUnit.Pixel); }
                L.YrB = ClockLayout.InkBounds(L.YearStr, L.Yf, fmt);
            }

            float gapDay = 26f * k;
            float gapYear = 20f * k;
            float col1W = cfg.ShowMonth ? Math.Max(L.DayB.Width, L.MoB.Width) : L.DayB.Width;
            float col1Left = 0f;
            float col2Left = col1Left + col1W + gapDay;
            float col3Left = col2Left + col2W + gapYear;
            float col3W = cfg.ShowYear ? L.YrB.Height : 0f;

            L.DayX = col1Left + (col1W - L.DayB.Width) / 2f - L.DayB.X;
            L.DayY = dayInkTop - L.DayB.Y; /* topo da tinta da data a 10% do topo */
            if (cfg.ShowMonth)
            {
                L.MoX = col1Left + (col1W - L.MoB.Width) / 2f - L.MoB.X;
                L.MoY = monthTop - L.MoB.Y;
            }
            for (int i = 0; i < 7; i++) L.RowX[i] += col2Left;
            if (cfg.ShowYear)
            {
                L.YearTx = col3Left - L.YrB.Y;
                /* topo da tinta do ano a 6 px da borda superior da janela (1 px é a margem) */
                float yearTop = Math.Max(0f, 6f - WindowMargin);
                L.YearTy = yearTop + L.YrB.X + L.YrB.Width;
            }

            float dateW = cfg.ShowYear ? (col3Left + col3W) : (col2Left + col2W);
            float maxX = dateW + L.ShDX;
            float maxY = Math.Max(targetH, monthBottom) + L.ShDY;
            float margin = WindowMargin;
            L.Tx = margin;
            L.Ty = margin;
            L.W = Math.Max(1, (int)Math.Ceiling(maxX + 2f * margin));
            L.H = Math.Max(1, (int)Math.Ceiling(maxY + 2f * margin));
            return L;
        }
    }

    /* Novo Calendário nativo: janela em camadas (alfa por pixel) com o bloco de data
       do BigClock (sem hora) e a lista de dias da semana. */
    internal sealed class CalendarForm : GadgetWindowBase, INativeGadget
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }
        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE { public int cx; public int cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLENDFUNCTION { public byte BlendOp; public byte BlendFlags; public byte SourceConstantAlpha; public byte AlphaFormat; }

        [DllImport("user32.dll")]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        private readonly SidebarApp _app;
        private readonly GadgetInfo _info;
        private readonly ClockToolbar _toolbar;
        private readonly System.Windows.Forms.Timer _hoverTimer;
        private readonly System.Windows.Forms.Timer _dayTimer;
        private bool _allowClose = false;
        private bool _toolbarShown = false;
        private bool _dragging = false;
        private Point _dragStartCursor;
        private Point _dragStartLoc;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00080000; /* WS_EX_LAYERED */
                return cp;
            }
        }

        public CalendarForm(SidebarApp app, GadgetInfo info, Point location, bool topMost)
            : base(app, info)
        {
            _app = app;
            _info = info;
            Text = "Sidebar 2026 - " + info.Name;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = location;
            TopMost = topMost;
            DoubleBuffered = true;
            try
            {
                string ico = Path.Combine(app.BaseDir, "app.ico");
                if (File.Exists(ico)) Icon = new Icon(ico);
            }
            catch (Exception) { }

            Size = CalendarSize();

            _toolbar = new ClockToolbar(this, info.Name, true);
            _hoverTimer = new System.Windows.Forms.Timer();
            _hoverTimer.Interval = 30;
            _hoverTimer.Tick += delegate { HoverTick(); };
            _dayTimer = new System.Windows.Forms.Timer();
            _dayTimer.Interval = 500;
            _dayTimer.Tick += delegate { Redraw(); };

            VisibleChanged += delegate
            {
                if (Visible)
                {
                    _hoverTimer.Start();
                    _dayTimer.Start();
                    ApplyConfig();
                }
                else
                {
                    _hoverTimer.Stop();
                    _dayTimer.Stop();
                    _toolbarShown = false;
                    _toolbar.Hide();
                }
            };
            HandleCreated += delegate { Redraw(); };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!_allowClose)
                {
                    e.Cancel = true;
                    _app.SavePosition(_info.Id, Location);
                    Hide();
                }
                else
                {
                    _hoverTimer.Stop();
                    _dayTimer.Stop();
                    _toolbar.AllowClose();
                    _toolbar.Close();
                }
            };
        }

        public override void AllowClose() { _allowClose = true; }
        public override void Reload() { Redraw(); }
        public override void NotifySettingsClosed(string action) { }

        public override void SyncTopMost()
        {
            try { _toolbar.TopMost = TopMost; } catch (Exception) { }
        }

        private CalendarConfig Cfg { get { return _app.GetCalendarConfig(); } }

        private Size CalendarSize()
        {
            return MeasureWindow(Cfg);
        }

        public static Size MeasureWindow(CalendarConfig cfg)
        {
            try
            {
                using (Bitmap bmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    CalendarLayout L = CalendarLayout.Build(cfg, g, StringFormat.GenericTypographic, DateTime.Now);
                    Size s = new Size(L.W, L.H);
                    L.DisposeFonts();
                    return s;
                }
            }
            catch (Exception) { return new Size(277, 124); }
        }

        public void ApplyConfig()
        {
            Size target = CalendarSize();
            if (Size != target) Size = target;
            KeepOnScreen();
            Redraw();
            if (_toolbarShown) PositionToolbar();
        }

        private void KeepOnScreen()
        {
            try
            {
                Rectangle wa = Screen.FromPoint(new Point(Left + Width / 2, Top + Height / 2)).WorkingArea;
                int nx = Left, ny = Top;
                int rightReserve = _toolbar.Width + 1;
                if (nx + Width + rightReserve > wa.Right) nx = wa.Right - Width - rightReserve;
                if (ny + Height > wa.Bottom) ny = wa.Bottom - Height;
                if (nx < wa.Left) nx = wa.Left;
                if (ny < wa.Top) ny = wa.Top;
                if (nx != Left || ny != Top) Location = new Point(nx, ny);
            }
            catch (Exception) { }
        }

        public void OpenOptions() { _app.OpenSettings(_info.Id, ""); }
        public void CloseFromToolbar() { _app.HideGadget(_info.Id); }

        internal Point GetToolbarLocation()
        {
            Rectangle wa = Screen.FromPoint(new Point(Left + Width / 2, Top + Height / 2)).WorkingArea;
            int x = Right + 1;
            if (x + _toolbar.Width > wa.Right) x = Left - _toolbar.Width - 1;
            return new Point(x, Top);
        }

        private void PositionToolbar()
        {
            try { _toolbar.Location = GetToolbarLocation(); } catch (Exception) { }
        }

        private void ShowToolbar()
        {
            _toolbar.TopMost = TopMost;
            PositionToolbar();
            if (!_toolbar.Visible) _toolbar.Show();
            try { _toolbar.BringToFront(); } catch (Exception) { }
        }

        private void HoverTick()
        {
            if (!Visible) return;
            POINT p;
            if (!GetCursorPos(out p)) return;
            Point pt = new Point(p.X, p.Y);
            bool over = new Rectangle(Location, Size).Contains(pt);
            if (!over && _toolbar.Visible)
            {
                if (new Rectangle(_toolbar.Location, _toolbar.Size).Contains(pt)) over = true;
                else if (_toolbar.Left >= Left)
                {
                    int gapW = _toolbar.Left - Right;
                    if (gapW > 0)
                    {
                        Rectangle gap = new Rectangle(Right, _toolbar.Top, gapW, _toolbar.Height);
                        if (gap.Contains(pt)) over = true;
                    }
                }
                else
                {
                    int gapW = Left - _toolbar.Right;
                    if (gapW > 0)
                    {
                        Rectangle gap = new Rectangle(_toolbar.Right, _toolbar.Top, gapW, _toolbar.Height);
                        if (gap.Contains(pt)) over = true;
                    }
                }
            }
            if (over)
            {
                if (!_toolbarShown || !_toolbar.Visible)
                {
                    _toolbarShown = true;
                    ShowToolbar();
                }
            }
            else if (_toolbarShown)
            {
                _toolbarShown = false;
                _toolbar.Hide();
            }
        }

        public void BeginDragFromCursor()
        {
            _dragStartCursor = Cursor.Position;
            _dragStartLoc = Location;
            _dragging = true;
        }

        public void UpdateDrag()
        {
            if (!_dragging) return;
            Point p = Cursor.Position;
            Location = new Point(_dragStartLoc.X + (p.X - _dragStartCursor.X), _dragStartLoc.Y + (p.Y - _dragStartCursor.Y));
            if (_toolbar.Visible) PositionToolbar();
        }

        public void EndDrag()
        {
            if (!_dragging) return;
            _dragging = false;
            _app.SavePosition(_info.Id, Location);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                _app.ShowGadgetMenu(this, _info);
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                BeginDragFromCursor();
                try { Capture = true; } catch (Exception) { }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            UpdateDrag();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging)
            {
                EndDrag();
                try { Capture = false; } catch (Exception) { }
            }
        }

        private void Redraw()
        {
            if (!IsHandleCreated) return;
            CalendarLayout L = null;
            try
            {
                StringFormat fmt = StringFormat.GenericTypographic;
                DateTime now = DateTime.Now;
                using (Bitmap measureBmp = new Bitmap(1, 1, PixelFormat.Format32bppArgb))
                using (Graphics mg = Graphics.FromImage(measureBmp))
                {
                    L = CalendarLayout.Build(Cfg, mg, fmt, now);
                }
                int W = L.W, H = L.H;
                if (Width != W || Height != H) Size = new Size(W, H);

                using (Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.Clear(Color.Transparent);
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.TextRenderingHint = TextRenderingHint.AntiAlias;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.TranslateTransform(L.Tx, L.Ty);

                        using (SolidBrush shadow = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                        using (SolidBrush bd = new SolidBrush(L.CD))
                        using (SolidBrush bAct = new SolidBrush(L.CH))
                        using (SolidBrush bGray = new SolidBrush(L.CInactive))
                        using (SolidBrush bLight = new SolidBrush(L.CLight))
                        {
                            /* sombras: dia grande, mês (se visível) e ano girado (se visível) */
                            g.DrawString(L.DayStr, L.DfBig, shadow, L.DayX + L.ShDX, L.DayY + L.ShDY, fmt);
                            if (L.ShowMonth)
                                g.DrawString(L.MonthStr, L.Mf, shadow, L.MoX + L.ShDX, L.MoY + L.ShDY, fmt);
                            if (L.ShowYear)
                            {
                                GraphicsState stS = g.Save();
                                g.TranslateTransform(L.YearTx + L.ShDX, L.YearTy + L.ShDY);
                                g.RotateTransform(-90f);
                                g.DrawString(L.YearStr, L.Yf, shadow, 0f, 0f, fmt);
                                g.Restore(stS);
                            }
                            /* sombra dos dias da semana (ativo em negrito; inativos 50%) */
                            for (int i = 0; i < 7; i++)
                            {
                                bool act = L.RowActive[i];
                                Font f = act ? L.DfActive : L.DfSmall;
                                g.DrawString(CalendarLayout.WeekOrder[i], f, shadow, L.RowX[i] + L.ShDX, L.RowY[i] + L.ShDY, fmt);
                            }

                            /* texto: dia grande (cor da data), mês e ano (cor do mês) */
                            g.DrawString(L.DayStr, L.DfBig, bd, L.DayX, L.DayY, fmt);
                            if (L.ShowMonth)
                                g.DrawString(L.MonthStr, L.Mf, bLight, L.MoX, L.MoY, fmt);
                            if (L.ShowYear)
                            {
                                GraphicsState stM = g.Save();
                                g.TranslateTransform(L.YearTx, L.YearTy);
                                g.RotateTransform(-90f);
                                g.DrawString(L.YearStr, L.Yf, bLight, 0f, 0f, fmt);
                                g.Restore(stM);
                            }

                            /* dias da semana: ativo (branco, negrito, tamanho cheio); inativos (cinza escuro, 50%) */
                            for (int i = 0; i < 7; i++)
                            {
                                bool act = L.RowActive[i];
                                Font f = act ? L.DfActive : L.DfSmall;
                                g.DrawString(CalendarLayout.WeekOrder[i], f, act ? bAct : bGray, L.RowX[i], L.RowY[i], fmt);
                            }
                        }
                    }
                    PushLayered(bmp, W, H, Cfg.TransparencyPercent);
                }
            }
            catch (Exception ex) { _app.Log("CalendarForm Redraw EX: " + ex.Message); }
            finally
            {
                if (L != null) L.DisposeFonts();
            }
        }

        private void PushLayered(Bitmap bmp, int w, int h, int transparencyPct)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;
            try
            {
                hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
                oldBitmap = SelectObject(memDc, hBitmap);
                POINT dst = new POINT();
                dst.X = Left;
                dst.Y = Top;
                SIZE size = new SIZE();
                size.cx = w;
                size.cy = h;
                POINT src = new POINT();
                src.X = 0;
                src.Y = 0;
                BLENDFUNCTION blend = new BLENDFUNCTION();
                blend.BlendOp = 0;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = (byte)ClockForm.AlphaFromTransparency(transparencyPct);
                blend.AlphaFormat = 1; /* AC_SRC_ALPHA */
                UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
            }
            finally
            {
                if (oldBitmap != IntPtr.Zero) SelectObject(memDc, oldBitmap);
                if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
                DeleteDC(memDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    }

    /* Opções nativas do Novo Calendário: fonte (20 padrões do Windows), cores de
       data/dia/mês, mostrar/ocultar mês e ano, e zoom de 15% a 100%. */
    internal sealed class CalendarSettingsForm : Form
    {
        private static readonly string[] Fonts = new string[] {
            "Segoe UI", "Arial", "Arial Black", "Calibri", "Cambria",
            "Candara", "Comic Sans MS", "Consolas", "Constantia", "Corbel",
            "Courier New", "Georgia", "Impact", "Lucida Console", "Lucida Sans Unicode",
            "Palatino Linotype", "Tahoma", "Times New Roman", "Trebuchet MS", "Verdana"
        };

        public CalendarConfig Config;
        private ComboBox _font;
        private Label _preview;
        private Font _previewFont;
        private Button _colDia, _colSem, _colMes;
        private CheckBox _chkMonth, _chkYear;
        private TrackBar _zoom;
        private Label _zoomVal;
        private TrackBar _transp;
        private Label _transpVal;
        private Color _cDia, _cSem, _cMes;

        public CalendarSettingsForm(CalendarConfig current)
        {
            Config = new CalendarConfig();
            if (current != null)
            {
                Config.Font = current.Font;
                Config.ScalePercent = current.ClampedScalePercent;
                Config.ShowMonth = current.ShowMonth;
                Config.ShowYear = current.ShowYear;
                Config.ColorDay = current.ColorDay;
                Config.ColorWeekday = current.ColorWeekday;
                Config.ColorMonth = current.ColorMonth;
                Config.TransparencyPercent = current.TransparencyPercent;
            }
            _cDia = Util.ParseHexColor(Config.ColorDay, Color.FromArgb(169, 200, 240));
            _cSem = Util.ParseHexColor(Config.ColorWeekday, Color.FromArgb(244, 248, 255));
            _cMes = Util.ParseHexColor(Config.ColorMonth, Color.FromArgb(152, 158, 170));

            Text = "Novo Calendário — Opções";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(384, 472);
            BackColor = Color.FromArgb(13, 20, 34);
            ForeColor = Color.FromArgb(232, 238, 252);
            Font = new Font("Segoe UI", 9f);

            int x0 = 20, xCtl = 105;

            Label lFont = new Label();
            lFont.Text = "Fonte";
            lFont.Location = new Point(x0, 22);
            lFont.AutoSize = true;
            Controls.Add(lFont);
            _font = new ComboBox();
            _font.DropDownStyle = ComboBoxStyle.DropDownList;
            _font.Location = new Point(xCtl, 18);
            _font.Width = 256;
            _font.BackColor = Color.FromArgb(17, 29, 51);
            _font.ForeColor = Color.FromArgb(232, 238, 252);
            _font.FlatStyle = FlatStyle.Flat;
            for (int i = 0; i < Fonts.Length; i++) _font.Items.Add(Fonts[i]);
            _font.SelectedItem = Config.Font;
            if (_font.SelectedIndex < 0) _font.SelectedIndex = 0;
            _font.SelectedIndexChanged += delegate { UpdateFontPreview(); };
            Controls.Add(_font);

            Label lPrev = new Label();
            lPrev.Text = "Pré-visualização da fonte (aplicada só ao clicar em OK)";
            lPrev.Location = new Point(x0, 58);
            lPrev.AutoSize = true;
            lPrev.ForeColor = Color.FromArgb(127, 147, 181);
            Controls.Add(lPrev);
            Panel prevBox = new Panel();
            prevBox.Location = new Point(x0, 78);
            prevBox.Size = new Size(344, 50);
            prevBox.BackColor = Color.FromArgb(9, 16, 29);
            prevBox.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(48, 74, 126), 1f))
                using (GraphicsPath gp = Util.RoundRectPath(0, 0, prevBox.Width - 1, prevBox.Height - 1, 10))
                    e.Graphics.DrawPath(p, gp);
            };
            _preview = new Label();
            _preview.Dock = DockStyle.Fill;
            _preview.TextAlign = ContentAlignment.MiddleCenter;
            _preview.BackColor = Color.Transparent;
            _preview.ForeColor = Color.FromArgb(232, 238, 252);
            _preview.Text = "14  Segunda  Dezembro";
            prevBox.Controls.Add(_preview);
            Controls.Add(prevBox);

            Label lCol = new Label();
            lCol.Text = "Cores";
            lCol.Location = new Point(x0, 152);
            lCol.AutoSize = true;
            Controls.Add(lCol);
            _colDia = MakeColorButton("Data", xCtl, 148, 78, _cDia);
            _colSem = MakeColorButton("Dia", xCtl + 84, 148, 78, _cSem);
            _colMes = MakeColorButton("Mês", xCtl + 168, 148, 78, _cMes);

            Label lShow = new Label();
            lShow.Text = "Mostrar";
            lShow.Location = new Point(x0, 196);
            lShow.AutoSize = true;
            Controls.Add(lShow);
            _chkMonth = MakeCheck("Mês", xCtl, 192, Config.ShowMonth, 78);
            _chkYear = MakeCheck("Ano", xCtl + 88, 192, Config.ShowYear, 78);

            Label lZoom = new Label();
            lZoom.Text = "Zoom";
            lZoom.Location = new Point(x0, 246);
            lZoom.AutoSize = true;
            Controls.Add(lZoom);
            _zoom = new TrackBar();
            _zoom.Minimum = CalendarConfig.MinScalePercent;
            _zoom.Maximum = CalendarConfig.MaxScalePercent;
            _zoom.TickFrequency = 5;
            _zoom.SmallChange = 5;
            _zoom.LargeChange = 10;
            _zoom.MinimumSize = new Size(0, 0);
            _zoom.AutoSize = false;
            _zoom.Size = new Size(196, 34);
            _zoom.Location = new Point(xCtl - 6, 234);
            _zoom.Value = Math.Max(_zoom.Minimum, Math.Min(_zoom.Maximum, Config.ScalePercent));
            _zoom.BackColor = Color.FromArgb(13, 20, 34);
            _zoom.ForeColor = Color.FromArgb(207, 224, 255);
            _zoom.ValueChanged += delegate { UpdateZoomLabel(); };
            Controls.Add(_zoom);
            _zoomVal = new Label();
            _zoomVal.AutoSize = true;
            _zoomVal.Location = new Point(xCtl + 196, 246);
            _zoomVal.ForeColor = Color.FromArgb(207, 224, 255);
            _zoomVal.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            Controls.Add(_zoomVal);
            UpdateZoomLabel();

            Label lTransp = new Label();
            lTransp.Text = "Transparência";
            lTransp.Location = new Point(x0, 304);
            lTransp.AutoSize = true;
            Controls.Add(lTransp);
            _transp = new TrackBar();
            _transp.Minimum = 0;
            _transp.Maximum = 100;
            _transp.TickFrequency = 10;
            _transp.SmallChange = 5;
            _transp.LargeChange = 10;
            _transp.MinimumSize = new Size(0, 0);
            _transp.AutoSize = false;
            _transp.Size = new Size(196, 34);
            _transp.Location = new Point(xCtl - 6, 292);
            _transp.Value = Math.Max(0, Math.Min(100, Config.TransparencyPercent));
            _transp.BackColor = Color.FromArgb(13, 20, 34);
            _transp.ForeColor = Color.FromArgb(207, 224, 255);
            _transp.ValueChanged += delegate { UpdateTranspLabel(); };
            Controls.Add(_transp);
            _transpVal = new Label();
            _transpVal.AutoSize = true;
            _transpVal.Location = new Point(xCtl + 196, 304);
            _transpVal.ForeColor = Color.FromArgb(207, 224, 255);
            _transpVal.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            Controls.Add(_transpVal);
            UpdateTranspLabel();

            Label lHint = new Label();
            lHint.Text = "Zoom 15%–100% (padrão 70%).";
            lHint.Location = new Point(x0, 340);
            lHint.AutoSize = true;
            lHint.ForeColor = Color.FromArgb(127, 147, 181);
            Controls.Add(lHint);
            Label lHint2 = new Label();
            lHint2.Text = "Transparência: 0% opaco — 100% quase invisível.";
            lHint2.Location = new Point(x0, 360);
            lHint2.AutoSize = true;
            lHint2.ForeColor = Color.FromArgb(127, 147, 181);
            Controls.Add(lHint2);
            Label lHint3 = new Label();
            lHint3.Text = "Cores: Data (dia), Dia (semana ativo) e Mês (mês/ano).";
            lHint3.Location = new Point(x0, 380);
            lHint3.AutoSize = true;
            lHint3.ForeColor = Color.FromArgb(127, 147, 181);
            Controls.Add(lHint3);

            Button ok = new Button();
            ok.Text = "OK";
            ok.Width = 88;
            ok.Height = 30;
            ok.Location = new Point(ClientSize.Width - 20 - 88 - 8 - 88, 418);
            ok.BackColor = Color.FromArgb(59, 130, 246);
            ok.ForeColor = Color.White;
            ok.FlatStyle = FlatStyle.Flat;
            ok.FlatAppearance.BorderSize = 0;
            ok.Click += OnOkClick;
            Button cancel = new Button();
            cancel.Text = "Cancelar";
            cancel.Width = 88;
            cancel.Height = 30;
            cancel.Location = new Point(ClientSize.Width - 20 - 88, 418);
            cancel.BackColor = Color.FromArgb(51, 65, 85);
            cancel.ForeColor = Color.White;
            cancel.FlatStyle = FlatStyle.Flat;
            cancel.FlatAppearance.BorderSize = 0;
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(ok);
            Controls.Add(cancel);

            UpdateColorButtons();
            UpdateFontPreview();
            FormClosed += delegate
            {
                if (_previewFont != null)
                {
                    try { _previewFont.Dispose(); } catch (Exception) { }
                    _previewFont = null;
                }
            };
        }

        private void UpdateFontPreview()
        {
            if (_preview == null) return;
            string name = (_font != null && _font.SelectedItem != null) ? _font.SelectedItem.ToString() : "Segoe UI";
            Font nf = null;
            try { nf = new Font(name, 20f, FontStyle.Regular, GraphicsUnit.Pixel); }
            catch (Exception) { nf = new Font("Segoe UI", 20f, FontStyle.Regular, GraphicsUnit.Pixel); }
            Font old = _previewFont;
            _previewFont = nf;
            _preview.Font = nf;
            if (old != null)
            {
                try { old.Dispose(); } catch (Exception) { }
            }
        }

        private Button MakeColorButton(string label, int x, int y, int w, Color color)
        {
            Button b = new Button();
            b.Text = label;
            b.Width = w;
            b.Height = 28;
            b.Location = new Point(x, y);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Color.FromArgb(70, 90, 130);
            b.Click += delegate
            {
                Color picked = PickColor(b.BackColor);
                if (b == _colDia) _cDia = picked;
                else if (b == _colSem) _cSem = picked;
                else _cMes = picked;
                UpdateColorButtons();
            };
            Controls.Add(b);
            return b;
        }

        private Color PickColor(Color current)
        {
            using (ColorDialog d = new ColorDialog())
            {
                d.Color = current;
                d.FullOpen = true;
                if (d.ShowDialog(this) == DialogResult.OK) return d.Color;
            }
            return current;
        }

        private void UpdateColorButtons()
        {
            ApplyColor(_colDia, _cDia);
            ApplyColor(_colSem, _cSem);
            ApplyColor(_colMes, _cMes);
        }

        private static void ApplyColor(Button b, Color c)
        {
            if (b == null) return;
            b.BackColor = c;
            int lum = (c.R * 299 + c.G * 587 + c.B * 114) / 1000;
            b.ForeColor = lum > 140 ? Color.Black : Color.White;
        }

        private CheckBox MakeCheck(string text, int x, int y, bool value, int width)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.Location = new Point(x, y);
            c.Width = width;
            c.Checked = value;
            c.AutoSize = false;
            c.ForeColor = Color.FromArgb(207, 224, 255);
            c.BackColor = Color.Transparent;
            Controls.Add(c);
            return c;
        }

        private void UpdateZoomLabel()
        {
            if (_zoomVal != null && _zoom != null) _zoomVal.Text = _zoom.Value + "%";
        }

        private void UpdateTranspLabel()
        {
            if (_transpVal != null && _transp != null) _transpVal.Text = _transp.Value + "%";
        }

        private void OnOkClick(object sender, EventArgs e)
        {
            Config.Font = _font.SelectedItem != null ? _font.SelectedItem.ToString() : "Segoe UI";
            Config.ShowMonth = _chkMonth.Checked;
            Config.ShowYear = _chkYear.Checked;
            Config.ScalePercent = Math.Max(CalendarConfig.MinScalePercent, Math.Min(CalendarConfig.MaxScalePercent, _zoom.Value));
            Config.TransparencyPercent = Math.Max(0, Math.Min(100, _transp.Value));
            Config.ColorDay = Util.ToHexColor(_cDia);
            Config.ColorWeekday = Util.ToHexColor(_cSem);
            Config.ColorMonth = Util.ToHexColor(_cMes);
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    /* Opções nativas do BigClock: fonte (20 padrões do Windows), cores, mostrar/ocultar
       e fundo transparente (alfa). */
    internal sealed class ClockSettingsForm : Form
    {
        private static readonly string[] Fonts = new string[] {
            "Segoe UI", "Arial", "Arial Black", "Calibri", "Cambria",
            "Candara", "Comic Sans MS", "Consolas", "Constantia", "Corbel",
            "Courier New", "Georgia", "Impact", "Lucida Console", "Lucida Sans Unicode",
            "Palatino Linotype", "Tahoma", "Times New Roman", "Trebuchet MS", "Verdana"
        };

        public ClockConfig Config;
        private ComboBox _font;
        private Button _colH, _colM, _colS;
        private CheckBox _chkSec, _chkDate, _chkYear, _chkTransp;
        private TrackBar _scale;
        private Label _scaleVal;
        private TrackBar _transp;
        private Label _transpVal;
        private Label _preview;
        private Font _previewFont;
        private Color _cH, _cM, _cS;

        public ClockSettingsForm(ClockConfig current)
        {
            Config = new ClockConfig();
            Config.Font = current.Font;
            Config.ShowSeconds = current.ShowSeconds;
            Config.ShowDate = current.ShowDate;
            Config.ShowYear = current.ShowYear;
            Config.Transparent = current.Transparent;
            Config.ColorHour = current.ColorHour;
            Config.ColorMin = current.ColorMin;
            Config.ColorSec = current.ColorSec;
            Config.ColorDate = current.ColorDate;
            Config.ScalePercent = current.ClampedScalePercent;
            Config.TransparencyPercent = current.TransparencyPercent;
            _cH = Util.ParseHexColor(Config.ColorHour, Color.FromArgb(244, 248, 255));
            _cM = Util.ParseHexColor(Config.ColorMin, Color.FromArgb(244, 248, 255));
            _cS = Util.ParseHexColor(Config.ColorSec, Color.FromArgb(159, 192, 255));

            Text = "BigClock — Opções";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(384, 506);
            BackColor = Color.FromArgb(13, 20, 34);
            ForeColor = Color.FromArgb(232, 238, 252);
            Font = new Font("Segoe UI", 9f);

            int x0 = 20, xCtl = 105;

            Label lFont = new Label();
            lFont.Text = "Fonte";
            lFont.Location = new Point(x0, 22);
            lFont.AutoSize = true;
            Controls.Add(lFont);
            _font = new ComboBox();
            _font.DropDownStyle = ComboBoxStyle.DropDownList;
            _font.Location = new Point(xCtl, 18);
            _font.Width = 256;
            _font.BackColor = Color.FromArgb(17, 29, 51);
            _font.ForeColor = Color.FromArgb(232, 238, 252);
            _font.FlatStyle = FlatStyle.Flat;
            for (int i = 0; i < Fonts.Length; i++) _font.Items.Add(Fonts[i]);
            _font.SelectedItem = Config.Font;
            if (_font.SelectedIndex < 0) _font.SelectedIndex = 0;
            _font.SelectedIndexChanged += delegate { UpdateFontPreview(); };
            Controls.Add(_font);

            /* pré-visualização da fonte: mostra o texto na fonte escolhida no combo,
               mas a alteração só é aplicada ao relógio ao clicar em OK */
            Label lPrev = new Label();
            lPrev.Text = "Pré-visualização da fonte (aplicada só ao clicar em OK)";
            lPrev.Location = new Point(x0, 58);
            lPrev.AutoSize = true;
            lPrev.ForeColor = Color.FromArgb(127, 147, 181);
            Controls.Add(lPrev);
            Panel prevBox = new Panel();
            prevBox.Location = new Point(x0, 78);
            prevBox.Size = new Size(344, 62);
            prevBox.BackColor = Color.FromArgb(9, 16, 29);
            prevBox.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(48, 74, 126), 1f))
                using (GraphicsPath gp = Util.RoundRectPath(0, 0, prevBox.Width - 1, prevBox.Height - 1, 10))
                    e.Graphics.DrawPath(p, gp);
            };
            _preview = new Label();
            _preview.Dock = DockStyle.Fill;
            _preview.TextAlign = ContentAlignment.MiddleCenter;
            _preview.BackColor = Color.Transparent;
            _preview.ForeColor = Color.FromArgb(232, 238, 252);
            _preview.Text = "20:58:08  Segunda";
            prevBox.Controls.Add(_preview);
            Controls.Add(prevBox);

            Label lCol = new Label();
            lCol.Text = "Cores";
            lCol.Location = new Point(x0, 164);
            lCol.AutoSize = true;
            Controls.Add(lCol);
            _colH = MakeColorButton("Hora", xCtl, 160, 84, _cH);
            _colM = MakeColorButton("Minutos", xCtl + 90, 160, 84, _cM);
            _colS = MakeColorButton("Segundos", xCtl + 180, 160, 76, _cS);

            Label lShow = new Label();
            lShow.Text = "Mostrar";
            lShow.Location = new Point(x0, 208);
            lShow.AutoSize = true;
            Controls.Add(lShow);
            _chkSec = MakeCheck("Segundos", xCtl, 204, Config.ShowSeconds, 84);
            _chkDate = MakeCheck("Data", xCtl + 88, 204, Config.ShowDate, 60);
            _chkYear = MakeCheck("Ano", xCtl + 152, 204, Config.ShowYear, 60);

            Label lSize = new Label();
            lSize.Text = "Tamanho";
            lSize.Location = new Point(x0, 258);
            lSize.AutoSize = true;
            Controls.Add(lSize);
            _scale = new TrackBar();
            _scale.Minimum = ClockConfig.MinScalePercent;
            _scale.Maximum = ClockConfig.MaxScalePercent;
            _scale.TickFrequency = 5;
            _scale.SmallChange = 5;
            _scale.LargeChange = 10;
            _scale.MinimumSize = new Size(0, 0);
            _scale.AutoSize = false;
            _scale.Size = new Size(196, 34);
            _scale.Location = new Point(xCtl - 6, 246);
            _scale.Value = Math.Max(_scale.Minimum, Math.Min(_scale.Maximum, Config.ScalePercent));
            _scale.BackColor = Color.FromArgb(13, 20, 34);
            _scale.ForeColor = Color.FromArgb(207, 224, 255);
            _scale.ValueChanged += delegate { UpdateScaleLabel(); };
            Controls.Add(_scale);
            _scaleVal = new Label();
            _scaleVal.AutoSize = true;
            _scaleVal.Location = new Point(xCtl + 196, 258);
            _scaleVal.ForeColor = Color.FromArgb(207, 224, 255);
            _scaleVal.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            Controls.Add(_scaleVal);
            UpdateScaleLabel();

            Label lTransp = new Label();
            lTransp.Text = "Transparência";
            lTransp.Location = new Point(x0, 310);
            lTransp.AutoSize = true;
            Controls.Add(lTransp);
            _transp = new TrackBar();
            _transp.Minimum = 0;
            _transp.Maximum = 100;
            _transp.TickFrequency = 10;
            _transp.SmallChange = 5;
            _transp.LargeChange = 10;
            _transp.MinimumSize = new Size(0, 0);
            _transp.AutoSize = false;
            _transp.Size = new Size(196, 34);
            _transp.Location = new Point(xCtl - 6, 298);
            _transp.Value = Math.Max(0, Math.Min(100, Config.TransparencyPercent));
            _transp.BackColor = Color.FromArgb(13, 20, 34);
            _transp.ForeColor = Color.FromArgb(207, 224, 255);
            _transp.ValueChanged += delegate { UpdateTranspLabel(); };
            Controls.Add(_transp);
            _transpVal = new Label();
            _transpVal.AutoSize = true;
            _transpVal.Location = new Point(xCtl + 196, 310);
            _transpVal.ForeColor = Color.FromArgb(207, 224, 255);
            _transpVal.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            Controls.Add(_transpVal);
            UpdateTranspLabel();

            _chkTransp = MakeCheck("Fundo transparente (alfa) — textos sobre o desktop", x0, 344, Config.Transparent, 360);
            Label lHint = new Label();
            lHint.Text = "Desmarque para fundo escuro sólido (sem borda e sem ícones).";
            lHint.Location = new Point(x0, 372);
            lHint.AutoSize = true;
            lHint.ForeColor = Color.FromArgb(127, 147, 181);
            Controls.Add(lHint);
            Label lHint2 = new Label();
            lHint2.Text = "Transparência: 0% opaco — 100% quase invisível (todo o relógio).";
            lHint2.Location = new Point(x0, 392);
            lHint2.AutoSize = true;
            lHint2.ForeColor = Color.FromArgb(127, 147, 181);
            Controls.Add(lHint2);
            Label lHint3 = new Label();
            lHint3.Text = "Tamanho: 15%–100% (100% = ref. 900 px; margem da janela 1 px).";
            lHint3.Location = new Point(x0, 412);
            lHint3.AutoSize = true;
            lHint3.ForeColor = Color.FromArgb(127, 147, 181);
            Controls.Add(lHint3);

            Button ok = new Button();
            ok.Text = "OK";
            ok.Width = 88;
            ok.Height = 30;
            ok.Location = new Point(ClientSize.Width - 20 - 88 - 8 - 88, 452);
            ok.BackColor = Color.FromArgb(59, 130, 246);
            ok.ForeColor = Color.White;
            ok.FlatStyle = FlatStyle.Flat;
            ok.FlatAppearance.BorderSize = 0;
            ok.Click += OnOkClick;
            Button cancel = new Button();
            cancel.Text = "Cancelar";
            cancel.Width = 88;
            cancel.Height = 30;
            cancel.Location = new Point(ClientSize.Width - 20 - 88, 452);
            cancel.BackColor = Color.FromArgb(51, 65, 85);
            cancel.ForeColor = Color.White;
            cancel.FlatStyle = FlatStyle.Flat;
            cancel.FlatAppearance.BorderSize = 0;
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(ok);
            Controls.Add(cancel);

            UpdateColorButtons();
            UpdateFontPreview();
            FormClosed += delegate
            {
                if (_previewFont != null)
                {
                    try { _previewFont.Dispose(); } catch (Exception) { }
                    _previewFont = null;
                }
            };
        }

        /* Atualiza apenas a pré-visualização interna do diálogo (não altera o relógio;
           a fonte escolhida só é aplicada de fato no OK). */
        private void UpdateFontPreview()
        {
            if (_preview == null) return;
            string name = (_font != null && _font.SelectedItem != null) ? _font.SelectedItem.ToString() : "Segoe UI";
            Font nf = null;
            try { nf = new Font(name, 22f, FontStyle.Regular, GraphicsUnit.Pixel); }
            catch (Exception) { nf = new Font("Segoe UI", 22f, FontStyle.Regular, GraphicsUnit.Pixel); }
            Font old = _previewFont;
            _previewFont = nf;
            _preview.Font = nf;
            if (old != null)
            {
                try { old.Dispose(); } catch (Exception) { }
            }
        }

        private Button MakeColorButton(string label, int x, int y, int w, Color color)
        {
            Button b = new Button();
            b.Text = label;
            b.Width = w;
            b.Height = 28;
            b.Location = new Point(x, y);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Color.FromArgb(70, 90, 130);
            b.Click += delegate
            {
                Color picked = PickColor(b.BackColor);
                if (b == _colH) _cH = picked;
                else if (b == _colM) _cM = picked;
                else _cS = picked;
                UpdateColorButtons();
            };
            Controls.Add(b);
            return b;
        }

        private Color PickColor(Color current)
        {
            using (ColorDialog d = new ColorDialog())
            {
                d.Color = current;
                d.FullOpen = true;
                if (d.ShowDialog(this) == DialogResult.OK) return d.Color;
            }
            return current;
        }

        private void UpdateScaleLabel()
        {
            if (_scaleVal != null && _scale != null) _scaleVal.Text = _scale.Value + "%";
        }

        private void UpdateTranspLabel()
        {
            if (_transpVal != null && _transp != null) _transpVal.Text = _transp.Value + "%";
        }

        private void UpdateColorButtons()
        {
            ApplyColor(_colH, _cH);
            ApplyColor(_colM, _cM);
            ApplyColor(_colS, _cS);
        }

        private static void ApplyColor(Button b, Color c)
        {
            if (b == null) return;
            b.BackColor = c;
            int lum = (c.R * 299 + c.G * 587 + c.B * 114) / 1000;
            b.ForeColor = lum > 140 ? Color.Black : Color.White;
        }

        private CheckBox MakeCheck(string text, int x, int y, bool value, int width)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.Location = new Point(x, y);
            c.Width = width;
            c.Checked = value;
            c.AutoSize = false;
            c.ForeColor = Color.FromArgb(207, 224, 255);
            c.BackColor = Color.Transparent;
            Controls.Add(c);
            return c;
        }

        private void OnOkClick(object sender, EventArgs e)
        {
            Config.Font = _font.SelectedItem != null ? _font.SelectedItem.ToString() : "Segoe UI";
            Config.ShowSeconds = _chkSec.Checked;
            Config.ShowDate = _chkDate.Checked;
            Config.ShowYear = _chkYear.Checked;
            Config.Transparent = _chkTransp.Checked;
            Config.ScalePercent = Math.Max(ClockConfig.MinScalePercent, Math.Min(ClockConfig.MaxScalePercent, _scale.Value));
            Config.TransparencyPercent = Math.Max(0, Math.Min(100, _transp.Value));
            Config.ColorHour = Util.ToHexColor(_cH);
            Config.ColorMin = Util.ToHexColor(_cM);
            Config.ColorSec = Util.ToHexColor(_cS);
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    /* Uma janela transparente (região arredondada) por gadget. */
    internal sealed class GadgetForm : GadgetWindowBase
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }
        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        private readonly SidebarApp _app;
        private readonly CoreWebView2Environment _env;
        private readonly GadgetInfo _info;
        private readonly string _shimJs;
        private WebView2 _web;
        private bool _allowClose = false;
        private bool _dragging = false;
        private Point _dragStartCursor;
        private Point _dragStartLoc;
        private System.Windows.Forms.Timer _hoverTimer;
        private bool _toolsVisible = false;
        private bool _ready = false;
        private Rectangle _cardRect = Rectangle.Empty;
        private Rectangle _toolsRect = Rectangle.Empty;

        public GadgetForm(SidebarApp app, CoreWebView2Environment env, GadgetInfo info, string shimJs, Point location, bool topMost)
            : base(app, info)
        {
            _app = app;
            _env = env;
            _info = info;
            _shimJs = shimJs;

            Text = "Sidebar 2026 - " + info.Name;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(7, 13, 24);
            MinimumSize = new Size(60, 40);
            Size = new Size(info.Width + 45, info.Height + 16);
            Location = location;
            TopMost = topMost;
            DoubleBuffered = true;
            try
            {
                string ico = Path.Combine(app.BaseDir, "app.ico");
                if (File.Exists(ico)) Icon = new Icon(ico);
            }
            catch (Exception) { }
            SetInitialRegion();

            _web = new WebView2();
            _web.Dock = DockStyle.Fill;
            _web.DefaultBackgroundColor = Color.FromArgb(7, 13, 24);
            Controls.Add(_web);

            _hoverTimer = new System.Windows.Forms.Timer();
            _hoverTimer.Interval = 15;
            _hoverTimer.Tick += delegate { HoverTick(); };
            VisibleChanged += delegate
            {
                if (Visible)
                {
                    if (_hoverTimer != null) _hoverTimer.Start();
                }
                else
                {
                    if (_hoverTimer != null) _hoverTimer.Stop();
                    if (_toolsVisible) SetToolsVisible(false);
                }
            };

            Load += OnLoadAsync;
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!_allowClose)
                {
                    e.Cancel = true;
                    _app.SavePosition(_info.Id, Location);
                    Hide();
                }
                else
                {
                    if (_hoverTimer != null) _hoverTimer.Stop();
                }
            };
        }

        public override void AllowClose() { _allowClose = true; }

        public override void Reload()
        {
            Dictionary<string, object> m = new Dictionary<string, object>();
            m["type"] = "reloadGadgets";
            Post(m);
        }

        public override void NotifySettingsClosed(string action)
        {
            Dictionary<string, object> m = new Dictionary<string, object>();
            m["type"] = "settingsClosed";
            m["closeAction"] = action;
            m["gadgetId"] = _info.Id;
            Post(m);
        }

        private void Post(Dictionary<string, object> msg)
        {
            try
            {
                if (_web != null && _web.CoreWebView2 != null)
                    _web.CoreWebView2.PostWebMessageAsJson(_app.ToJson(msg));
            }
            catch (Exception) { }
        }

        private void SetInitialRegion()
        {
            try
            {
                using (GraphicsPath gp = Util.RoundRectPath(8, 8, _info.Width, _info.Height, 16))
                {
                    Region old = Region;
                    Region = new Region(gp);
                    if (old != null) old.Dispose();
                }
            }
            catch (Exception) { }
        }

        private async void OnLoadAsync(object sender, EventArgs e)
        {
            try
            {
                _ready = false;
                await _web.EnsureCoreWebView2Async(_env);
                CoreWebView2 core = _web.CoreWebView2;
                try
                {
                    _web.DefaultBackgroundColor = Color.FromArgb(7, 13, 24);
                }
                catch (Exception) { }
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreDevToolsEnabled = true;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.IsBuiltInErrorPageEnabled = true;
                core.SetVirtualHostNameToFolderMapping("app.local", _app.BaseDir, CoreWebView2HostResourceAccessKind.Allow);
                if (!string.IsNullOrEmpty(_shimJs))
                    await core.AddScriptToExecuteOnDocumentCreatedAsync(_shimJs);
                core.WebMessageReceived += OnWebMessageReceived;
                core.Navigate("https://app.local/ui/shell.html?id=" + Uri.EscapeDataString(_info.Id));
            }
            catch (Exception ex)
            {
                _app.Log("GadgetForm load EX " + _info.Id + ": " + ex.Message);
            }
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                Dictionary<string, object> msg = _app.FromJson(e.WebMessageAsJson);
                if (msg == null) return;
                string type = Util.GetStr(msg, "type", "");
                switch (type)
                {
                    case "getGadget":
                        Dictionary<string, object> resp = new Dictionary<string, object>();
                        resp["type"] = "gadget";
                        resp["gadget"] = _info.Json;
                        Post(resp);
                        break;
                    case "setContentSize":
                        Dictionary<string, object> lm = msg;
                        BeginInvoke(new Action(delegate { ApplyLayout(lm); }));
                        break;
                    case "dragStart":
                        int sx = Util.GetInt(msg, "screenX", 0);
                        int sy = Util.GetInt(msg, "screenY", 0);
                        BeginInvoke(new Action(delegate { BeginDrag(sx, sy); }));
                        break;
                    case "dragMove":
                        int mx = Util.GetInt(msg, "screenX", 0);
                        int my = Util.GetInt(msg, "screenY", 0);
                        BeginInvoke(new Action(delegate { MoveDrag(mx, my); }));
                        break;
                    case "dragEnd":
                        BeginInvoke(new Action(EndDrag));
                        break;
                    case "openSettings":
                        string url = Util.GetStr(msg, "url", "");
                        BeginInvoke(new Action(delegate { _app.OpenSettings(_info.Id, url); }));
                        break;
                    case "hideGadget":
                        BeginInvoke(new Action(delegate { _app.HideGadget(_info.Id); }));
                        break;
                    case "contextMenu":
                        BeginInvoke(new Action(delegate { _app.ShowGadgetMenu(this, _info); }));
                        break;
                    case "setWindowOpacity":
                        /* transparência real da janela (Form.Opacity) para gadgets WebView2 */
                        double op = 1.0;
                        try
                        {
                            object ov;
                            if (msg.TryGetValue("opacity", out ov) && ov != null)
                                op = Convert.ToDouble(ov, System.Globalization.CultureInfo.InvariantCulture);
                        }
                        catch (Exception) { op = 1.0; }
                        double clampedOp = Math.Max(0.2, Math.Min(1.0, op));
                        BeginInvoke(new Action(delegate
                        {
                            try { Opacity = clampedOp; } catch (Exception) { }
                        }));
                        break;
                }
            }
            catch (Exception) { }
        }

        private void ApplyLayout(Dictionary<string, object> msg)
        {
            try
            {
                int w = Util.GetInt(msg, "width", _info.Width + 45);
                int h = Util.GetInt(msg, "height", _info.Height + 16);
                if (w < 60) w = 60;
                if (h < 40) h = 40;
                int right = Right;
                int top = Top;
                Size = new Size(w, h);
                Left = right - w;
                Top = top;

                _cardRect = Rectangle.Empty;
                _toolsRect = Rectangle.Empty;
                object rv;
                if (msg != null && msg.TryGetValue("regions", out rv) && rv != null)
                {
                    object[] arr = rv as object[];
                    if (arr != null)
                    {
                        int idx = 0;
                        foreach (object o in arr)
                        {
                            Dictionary<string, object> r = o as Dictionary<string, object>;
                            if (r == null) continue;
                            int x = Util.GetInt(r, "x", 0);
                            int y = Util.GetInt(r, "y", 0);
                            int rw = Util.GetInt(r, "w", 0);
                            int rh = Util.GetInt(r, "h", 0);
                            if (rw <= 0 || rh <= 0) continue;
                            if (idx == 0) _cardRect = new Rectangle(x, y, rw, rh);
                            else if (idx == 1) _toolsRect = new Rectangle(x, y, rw, rh);
                            idx++;
                        }
                    }
                }
                _ready = true;
                ApplyRegion();
                if (_toolsVisible) SendToolsVisible(true); /* ressincroniza CSS após reload/layout */
            }
            catch (Exception ex) { _app.Log("ApplyLayout EX: " + ex.Message); }
        }

        /* Região da janela: cartão sempre; barra só quando visível (hover). */
        private void ApplyRegion()
        {
            try
            {
                Region region = null;
                if (_cardRect.Width > 0 && _cardRect.Height > 0)
                {
                    using (GraphicsPath gp = Util.RoundRectPath(_cardRect.X, _cardRect.Y, _cardRect.Width, _cardRect.Height, 16))
                        region = new Region(gp);
                }
                if (_toolsVisible && _toolsRect.Width > 0 && _toolsRect.Height > 0)
                {
                    using (GraphicsPath gp = Util.RoundRectPath(_toolsRect.X, _toolsRect.Y, _toolsRect.Width, _toolsRect.Height, 9))
                    {
                        if (region == null) region = new Region(gp);
                        else region.Union(gp);
                    }
                }
                if (region == null) region = new Region(new Rectangle(0, 0, Width, Height));
                Region old = Region;
                Region = region;
                if (old != null) old.Dispose();
            }
            catch (Exception) { }
        }

        private bool IsCursorOverToolsArea()
        {
            if (_cardRect.Width <= 0) return false;
            POINT p;
            if (!GetCursorPos(out p)) return false;
            Point pt = new Point(p.X, p.Y);
            Point origin = Location;
            Rectangle card = new Rectangle(origin.X + _cardRect.X, origin.Y + _cardRect.Y, _cardRect.Width, _cardRect.Height);
            if (card.Contains(pt)) return true;
            if (_toolsRect.Width > 0)
            {
                Rectangle tools = new Rectangle(origin.X + _toolsRect.X, origin.Y + _toolsRect.Y, _toolsRect.Width, _toolsRect.Height);
                if (tools.Contains(pt)) return true;
                /* o vão de 1px entre o cartão e a barra (à direita) também conta como hover */
                if (_toolsRect.X >= _cardRect.X)
                {
                    int gapW = _toolsRect.X - (_cardRect.X + _cardRect.Width);
                    if (gapW > 0)
                    {
                        Rectangle gap = new Rectangle(origin.X + _cardRect.X + _cardRect.Width, origin.Y + _toolsRect.Y, gapW, _toolsRect.Height);
                        if (gap.Contains(pt)) return true;
                    }
                }
                else
                {
                    int gapW = _cardRect.X - (_toolsRect.X + _toolsRect.Width);
                    if (gapW > 0)
                    {
                        Rectangle gap = new Rectangle(origin.X + _toolsRect.X + _toolsRect.Width, origin.Y + _toolsRect.Y, gapW, _toolsRect.Height);
                        if (gap.Contains(pt)) return true;
                    }
                }
            }
            return false;
        }

        private void HoverTick()
        {
            if (!Visible || !_ready) return;
            bool over = IsCursorOverToolsArea();
            if (over)
            {
                if (!_toolsVisible) SetToolsVisible(true);
            }
            else if (_toolsVisible)
            {
                /* oculta no próximo tick (~15 ms) após o cursor sair */
                SetToolsVisible(false);
            }
        }

        private void SendToolsVisible(bool visible)
        {
            Dictionary<string, object> m = new Dictionary<string, object>();
            m["type"] = "setToolsVisible";
            m["visible"] = visible;
            Post(m);
        }

        private void SetToolsVisible(bool visible)
        {
            if (_toolsVisible == visible) return;
            _toolsVisible = visible;
            ApplyRegion();
            SendToolsVisible(visible);
        }

        private void BeginDrag(int screenX, int screenY)
        {
            _dragStartCursor = new Point(screenX, screenY);
            _dragStartLoc = Location;
            _dragging = true;
            _app.Log("dragStart " + _info.Id + " screen=" + screenX + "," + screenY + " loc=" + _dragStartLoc.X + "," + _dragStartLoc.Y);
        }

        private void MoveDrag(int screenX, int screenY)
        {
            if (!_dragging) return;
            int nx = _dragStartLoc.X + (screenX - _dragStartCursor.X);
            int ny = _dragStartLoc.Y + (screenY - _dragStartCursor.Y);
            Location = new Point(nx, ny);
        }

        private void EndDrag()
        {
            if (!_dragging) return;
            _dragging = false;
            _app.SavePosition(_info.Id, Location);
            _app.Log("dragEnd " + _info.Id + " loc=" + Location.X + "," + Location.Y);
        }
    }

    /* Gerenciador: bandeja, configuração, ambiente WebView2 e janelas dos gadgets. */
    internal sealed class SidebarApp : ApplicationContext
    {
        private readonly string _baseDir;
        private readonly string _dataDir;
        private readonly string _configPath;
        private readonly string _logPath;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private string _shimJs = "";
        private CoreWebView2Environment _env;
        private bool _initialized = false;
        private bool _quitting = false;
        private bool _topMost = false;
        private bool _showTray = true;
        private readonly List<string> _hidden = new List<string>();
        private readonly Dictionary<string, Point> _positions = new Dictionary<string, Point>();
        private readonly Dictionary<string, Point> _defaultPositions = new Dictionary<string, Point>();
        private readonly List<GadgetInfo> _infos = new List<GadgetInfo>();
        private readonly Dictionary<string, GadgetWindowBase> _forms = new Dictionary<string, GadgetWindowBase>();
        private ClockConfig _clock = new ClockConfig();
        private CalendarConfig _calendar = new CalendarConfig();
        private bool _hadHiddenConfig = false;
        private readonly Control _sync = new Control();
        private EventWaitHandle _showEvent;
        private Thread _showThread;
        private NotifyIcon _tray;
        private ContextMenuStrip _menu;
        private ToolStripMenuItem _topMostItem;
        private ToolStripMenuItem _trayItem;
        private ToolStripMenuItem _gadgetsItem;
        private ManagerForm _managerForm;

        public string BaseDir { get { return _baseDir; } }
        public bool Quitting { get { return _quitting; } }

        public SidebarApp()
        {
            _baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sidebar2026");
            Directory.CreateDirectory(_dataDir);
            _configPath = Path.Combine(_dataDir, "host.json");
            _logPath = Path.Combine(_dataDir, "log.txt");
            try { _shimJs = File.ReadAllText(Path.Combine(_baseDir, "ui", "system-shim.js"), Encoding.UTF8); } catch (Exception) { }

            IntPtr syncHandle = _sync.Handle; /* garante handle para BeginInvoke */
            LoadConfig();
            BuildTray();
            StartShowListener();
            InitializeAsync();
        }

        public string ToJson(object o) { return _json.Serialize(o); }

        public Dictionary<string, object> FromJson(string s)
        {
            try { return _json.DeserializeObject(s) as Dictionary<string, object>; }
            catch (Exception) { return null; }
        }

        public void Log(string text)
        {
            try { File.AppendAllText(_logPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + text + "\r\n", new UTF8Encoding(false)); }
            catch (Exception) { }
        }

        /* ---------- configuração ---------- */
        private void LoadConfig()
        {
            _topMost = false; /* "Sempre no topo" não é padrão */
            _showTray = true;
            _hidden.Clear();
            _hadHiddenConfig = false;
            _positions.Clear();
            try
            {
                if (File.Exists(_configPath))
                {
                    Dictionary<string, object> d = _json.DeserializeObject(File.ReadAllText(_configPath, Encoding.UTF8)) as Dictionary<string, object>;
                    if (d != null)
                    {
                        _topMost = Util.GetBool(d, "topMost", false);
                        _showTray = Util.GetBool(d, "tray", true);
                        object hv;
                        if (d.TryGetValue("hidden", out hv) && hv != null)
                        {
                            _hadHiddenConfig = true;
                            object[] arr = hv as object[];
                            if (arr != null) { foreach (object o in arr) { if (o != null) _hidden.Add(Convert.ToString(o)); } }
                        }
                        object pv;
                        if (d.TryGetValue("positions", out pv) && pv != null)
                        {
                            Dictionary<string, object> pm = pv as Dictionary<string, object>;
                            if (pm != null)
                            {
                                foreach (KeyValuePair<string, object> kv in pm)
                                {
                                    Dictionary<string, object> p = kv.Value as Dictionary<string, object>;
                                    if (p == null) continue;
                                    _positions[kv.Key] = new Point(Util.GetInt(p, "x", 0), Util.GetInt(p, "y", 0));
                                }
                            }
                        }
                        object cv;
                        if (d.TryGetValue("clock", out cv) && cv != null)
                        {
                            Dictionary<string, object> cm = cv as Dictionary<string, object>;
                            if (cm != null)
                            {
                                ClockConfig c = new ClockConfig();
                                c.Font = Util.GetStr(cm, "font", c.Font);
                                c.ShowSeconds = Util.GetBool(cm, "showSeconds", true);
                                c.ShowDate = Util.GetBool(cm, "showDate", true);
                                c.ShowYear = Util.GetBool(cm, "showYear", true);
                                c.Transparent = Util.GetBool(cm, "transparent", true);
                                c.ColorHour = Util.GetStr(cm, "colorHour", c.ColorHour);
                                c.ColorMin = Util.GetStr(cm, "colorMin", c.ColorMin);
                                c.ColorSec = Util.GetStr(cm, "colorSec", c.ColorSec);
                                c.ColorDate = Util.GetStr(cm, "colorDate", c.ColorDate);
                                /* sizeVersion 2: referência 900×312 e padrão inicial 70%.
                                   Configs da versão anterior (referência 600×208) migram para 70%. */
                                int sizeVersion = Util.GetInt(cm, "sizeVersion", 0);
                                if (sizeVersion >= 2)
                                    c.ScalePercent = Math.Max(ClockConfig.MinScalePercent, Math.Min(ClockConfig.MaxScalePercent, Util.GetInt(cm, "scalePercent", ClockConfig.DefaultScalePercent)));
                                else
                                    c.ScalePercent = ClockConfig.DefaultScalePercent;
                                c.TransparencyPercent = Math.Max(0, Math.Min(100, Util.GetInt(cm, "transparency", 0)));
                                _clock = c;
                            }
                        }
                        object calv;
                        if (d.TryGetValue("calendar", out calv) && calv != null)
                        {
                            Dictionary<string, object> cm2 = calv as Dictionary<string, object>;
                            if (cm2 != null)
                            {
                                CalendarConfig c2 = new CalendarConfig();
                                c2.Font = Util.GetStr(cm2, "font", c2.Font);
                                c2.ScalePercent = Math.Max(CalendarConfig.MinScalePercent, Math.Min(CalendarConfig.MaxScalePercent, Util.GetInt(cm2, "scalePercent", CalendarConfig.DefaultScalePercent)));
                                c2.ShowMonth = Util.GetBool(cm2, "showMonth", true);
                                c2.ShowYear = Util.GetBool(cm2, "showYear", true);
                                c2.ColorDay = Util.GetStr(cm2, "colorDay", c2.ColorDay);
                                c2.ColorWeekday = Util.GetStr(cm2, "colorWeekday", c2.ColorWeekday);
                                c2.ColorMonth = Util.GetStr(cm2, "colorMonth", c2.ColorMonth);
                                c2.TransparencyPercent = Math.Max(0, Math.Min(100, Util.GetInt(cm2, "transparency", 0)));
                                _calendar = c2;
                            }
                        }
                    }
                }
            }
            catch (Exception) { }
        }

        public ClockConfig GetClockConfig() { return _clock; }

        public void ApplyClockConfig(string id, ClockConfig cfg)
        {
            _clock = cfg;
            SaveConfig();
            GadgetWindowBase w;
            if (_forms.TryGetValue(id, out w))
            {
                ClockForm cf = w as ClockForm;
                if (cf != null) cf.ApplyConfig();
            }
        }

        public CalendarConfig GetCalendarConfig() { return _calendar; }

        public void ApplyCalendarConfig(string id, CalendarConfig cfg)
        {
            _calendar = cfg;
            SaveConfig();
            GadgetWindowBase w;
            if (_forms.TryGetValue(id, out w))
            {
                CalendarForm cf = w as CalendarForm;
                if (cf != null) cf.ApplyConfig();
            }
        }

        private void SaveConfig()
        {
            try
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["topMost"] = _topMost;
                d["tray"] = _showTray;
                d["hidden"] = _hidden.ToArray();
                Dictionary<string, object> pm = new Dictionary<string, object>();
                foreach (KeyValuePair<string, Point> kv in _positions)
                {
                    Dictionary<string, object> p = new Dictionary<string, object>();
                    p["x"] = kv.Value.X;
                    p["y"] = kv.Value.Y;
                    pm[kv.Key] = p;
                }
                d["positions"] = pm;
                Dictionary<string, object> ck = new Dictionary<string, object>();
                ck["font"] = _clock.Font;
                ck["showSeconds"] = _clock.ShowSeconds;
                ck["showDate"] = _clock.ShowDate;
                ck["showYear"] = _clock.ShowYear;
                ck["transparent"] = _clock.Transparent;
                ck["colorHour"] = _clock.ColorHour;
                ck["colorMin"] = _clock.ColorMin;
                ck["colorSec"] = _clock.ColorSec;
                ck["colorDate"] = _clock.ColorDate;
                ck["scalePercent"] = _clock.ClampedScalePercent;
                ck["transparency"] = Math.Max(0, Math.Min(100, _clock.TransparencyPercent));
                ck["sizeVersion"] = 2;
                d["clock"] = ck;
                Dictionary<string, object> cal = new Dictionary<string, object>();
                cal["font"] = _calendar.Font;
                cal["scalePercent"] = _calendar.ClampedScalePercent;
                cal["showMonth"] = _calendar.ShowMonth;
                cal["showYear"] = _calendar.ShowYear;
                cal["colorDay"] = _calendar.ColorDay;
                cal["colorWeekday"] = _calendar.ColorWeekday;
                cal["colorMonth"] = _calendar.ColorMonth;
                cal["transparency"] = Math.Max(0, Math.Min(100, _calendar.TransparencyPercent));
                d["calendar"] = cal;
                File.WriteAllText(_configPath, _json.Serialize(d), new UTF8Encoding(false));
            }
            catch (Exception) { }
        }

        public void SavePosition(string id, Point p)
        {
            if (string.IsNullOrEmpty(id)) return;
            _positions[id] = p;
            SaveConfig();
        }

        /* ---------- descoberta de gadgets ---------- */
        private void DiscoverGadgets()
        {
            _infos.Clear();
            string gadgetsDir = Path.Combine(_baseDir, "gadgets");
            if (!Directory.Exists(gadgetsDir)) return;
            string[] dirs = Directory.GetDirectories(gadgetsDir);
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            foreach (string dir in dirs)
            {
                string manifestPath = Path.Combine(dir, "gadget.json");
                if (!File.Exists(manifestPath)) continue;
                try
                {
                    Dictionary<string, object> m = _json.DeserializeObject(File.ReadAllText(manifestPath, Encoding.UTF8)) as Dictionary<string, object>;
                    if (m == null) continue;
                    string folder = Path.GetFileName(dir);
                    GadgetInfo g = new GadgetInfo();
                    g.Folder = folder;
                    g.Id = Util.GetStr(m, "id", folder);
                    g.Name = Util.GetStr(m, "name", g.Id);
                    g.Width = Util.GetInt(m, "width", 300);
                    g.Height = Util.GetInt(m, "height", 220);
                    g.Native = Util.GetStr(m, "native", "");
                    string settingsFile = Util.GetStr(m, "settings", "settings.html");
                    g.HasSettings = (g.Native == "clock" || g.Native == "calendar") || File.Exists(Path.Combine(dir, settingsFile));
                    Dictionary<string, object> j = new Dictionary<string, object>();
                    j["id"] = g.Id;
                    j["name"] = g.Name;
                    j["version"] = Util.GetStr(m, "version", "1.0.0");
                    j["description"] = Util.GetStr(m, "description", "");
                    j["entry"] = Util.GetStr(m, "entry", "index.html");
                    j["width"] = g.Width;
                    j["height"] = g.Height;
                    j["icon"] = Util.GetStr(m, "icon", "");
                    j["base"] = "https://app.local/gadgets/" + Uri.EscapeDataString(folder) + "/";
                    j["hasSettings"] = g.HasSettings;
                    j["native"] = g.Native;
                    object vv;
                    j["hasViews"] = (m.TryGetValue("views", out vv) && vv != null);
                    g.Json = j;
                    _infos.Add(g);
                }
                catch (Exception) { }
            }
        }

        private GadgetInfo FindInfo(string id)
        {
            foreach (GadgetInfo g in _infos)
            {
                if (g.Id == id) return g;
            }
            return null;
        }

        private static bool IsOnAnyScreen(Point p)
        {
            foreach (Screen s in Screen.AllScreens)
            {
                Rectangle r = s.WorkingArea;
                r.Inflate(60, 60);
                if (r.Contains(p)) return true;
            }
            return false;
        }

        /* ---------- inicialização WebView2 + janelas ---------- */
        private async void InitializeAsync()
        {
            try
            {
                string wvData = Path.Combine(_dataDir, "WebView2");
                Directory.CreateDirectory(wvData);
                CoreWebView2EnvironmentOptions options = null;
                string dbgPort = Environment.GetEnvironmentVariable("SIDEBAR2026_REMOTE_DEBUG");
                if (!string.IsNullOrEmpty(dbgPort))
                {
                    options = new CoreWebView2EnvironmentOptions();
                    options.AdditionalBrowserArguments = "--remote-debugging-port=" + dbgPort;
                    Log("remote debug port " + dbgPort);
                }
                _env = await CoreWebView2Environment.CreateAsync(null, wvData, options);
                DiscoverGadgets();
                _initialized = true;

                /* na primeira execução (sem host.json), o único gadget ativo padrão é o BigClock */
                if (!_hadHiddenConfig)
                {
                    _hidden.Clear();
                    foreach (GadgetInfo gd in _infos)
                    {
                        if (!string.Equals(gd.Id, "bigclock", StringComparison.OrdinalIgnoreCase))
                            _hidden.Add(gd.Id);
                    }
                    SaveConfig();
                }

                int nextY = 8;
                int colRight = Screen.PrimaryScreen.WorkingArea.Right;
                int colWidth = 0;
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                foreach (GadgetInfo g in _infos)
                {
                    /* WebView2: janela = cartão + 8px esq + 1px vão + 28px barra à direita + 8px dir = cartão + 45
                       Nativos (BigClock / Novo Calendário): janela = só o conteúdo; reserva 1px + 28px da barra à direita */
                    int w, h;
                    if (g.Native == "clock")
                    {
                        w = _clock.WindowWidth + 29;
                        h = _clock.WindowHeight;
                    }
                    else if (g.Native == "calendar")
                    {
                        Size csz = CalendarForm.MeasureWindow(_calendar);
                        w = csz.Width + 29;
                        h = csz.Height;
                    }
                    else
                    {
                        w = g.Width + 45;
                        h = g.Height + 16;
                    }
                    if (nextY > 8 && nextY + h > wa.Bottom - 4)
                    {
                        colRight -= colWidth + 10;
                        colWidth = 0;
                        nextY = 8;
                    }
                    _defaultPositions[g.Id] = new Point(colRight - w, nextY);
                    if (w > colWidth) colWidth = w;
                    nextY += h + 10;
                }

                RefreshGadgetsMenu();
                foreach (GadgetInfo g in _infos)
                {
                    if (_hidden.Contains(g.Id)) continue;
                    ShowGadgetInternal(g);
                }
                if (Environment.GetEnvironmentVariable("SIDEBAR2026_OPEN_MANAGER") == "1") OpenManager();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível iniciar o WebView2.\r\n\r\n" + ex.Message, "Sidebar 2026", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private GadgetWindowBase EnsureForm(GadgetInfo g)
        {
            GadgetWindowBase f;
            if (_forms.TryGetValue(g.Id, out f)) return f;
            Point pos;
            if (!_positions.TryGetValue(g.Id, out pos))
            {
                if (!_defaultPositions.TryGetValue(g.Id, out pos)) pos = new Point(100, 100);
            }
            if (!IsOnAnyScreen(pos))
            {
                if (_defaultPositions.ContainsKey(g.Id)) pos = _defaultPositions[g.Id];
            }
            if (g.Native == "clock") f = new ClockForm(this, g, pos, _topMost);
            else if (g.Native == "calendar") f = new CalendarForm(this, g, pos, _topMost);
            else f = new GadgetForm(this, _env, g, _shimJs, pos, _topMost);
            _forms[g.Id] = f;
            return f;
        }

        private void ShowGadgetInternal(GadgetInfo g)
        {
            if (g == null) return;
            bool native = (g.Native == "clock" || g.Native == "calendar");
            if (_env == null && !native) return;
            GadgetWindowBase f = EnsureForm(g);
            if (!f.Visible) f.Show();
        }

        private void ShowAllVisible()
        {
            if (!_initialized) return;
            foreach (GadgetInfo g in _infos)
            {
                if (_hidden.Contains(g.Id)) continue;
                ShowGadgetInternal(g);
            }
        }

        private void HideAllVisible()
        {
            foreach (GadgetWindowBase f in _forms.Values)
            {
                try { if (f.Visible) f.Hide(); } catch (Exception) { }
            }
        }

        private void ToggleAllVisible()
        {
            bool any = false;
            foreach (GadgetInfo g in _infos)
            {
                if (_hidden.Contains(g.Id)) continue;
                GadgetWindowBase f;
                if (_forms.TryGetValue(g.Id, out f) && f.Visible) { any = true; break; }
            }
            if (any) HideAllVisible();
            else ShowAllVisible();
        }

        /* ---------- mostrar/ocultar/posicionar gadget ---------- */
        public void HideGadget(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (!_hidden.Contains(id)) _hidden.Add(id);
            GadgetWindowBase f;
            if (_forms.TryGetValue(id, out f))
            {
                try { _positions[id] = f.Location; } catch (Exception) { }
                try { if (f.Visible) f.Hide(); } catch (Exception) { }
            }
            SaveConfig();
            RefreshGadgetsMenu();
            BroadcastManagerState();
            Log("gadget " + id + " hidden=True");
        }

        public void ShowGadget(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            _hidden.Remove(id);
            SaveConfig();
            GadgetInfo g = FindInfo(id);
            if (g != null && (_env != null || g.Native == "clock" || g.Native == "calendar"))
            {
                GadgetWindowBase f = EnsureForm(g);
                if (!f.Visible) f.Show();
                f.Activate();
            }
            RefreshGadgetsMenu();
            BroadcastManagerState();
            Log("gadget " + id + " hidden=False");
        }

        private void ToggleGadgetHidden(string id)
        {
            if (_hidden.Contains(id)) ShowGadget(id);
            else HideGadget(id);
        }

        /* ---------- bandeja ---------- */
        private void BuildTray()
        {
            _menu = new ContextMenuStrip();

            ToolStripMenuItem showItem = new ToolStripMenuItem("Mostrar / ocultar Sidebar");
            showItem.Click += delegate { ToggleAllVisible(); };

            ToolStripMenuItem managerItem = new ToolStripMenuItem("Gerenciar gadgets...");
            managerItem.Click += delegate { OpenManager(); };

            _gadgetsItem = new ToolStripMenuItem("Gadgets");

            _topMostItem = new ToolStripMenuItem("Sempre no topo");
            _topMostItem.Checked = _topMost;
            _topMostItem.Click += delegate { SetTopMost(!_topMost); };

            _trayItem = new ToolStripMenuItem("Mostrar ícone na bandeja");
            _trayItem.Checked = _showTray;
            _trayItem.Click += delegate { SetTrayVisible(!_showTray); };

            ToolStripMenuItem folderItem = new ToolStripMenuItem("Abrir pasta de gadgets");
            folderItem.Click += delegate
            {
                try
                {
                    string dir = Path.Combine(_baseDir, "gadgets");
                    Directory.CreateDirectory(dir);
                    System.Diagnostics.Process.Start("explorer.exe", dir);
                }
                catch (Exception) { }
            };

            ToolStripMenuItem reloadItem = new ToolStripMenuItem("Recarregar gadgets");
            reloadItem.Click += delegate
            {
                foreach (GadgetWindowBase f in _forms.Values) { try { f.Reload(); } catch (Exception) { } }
            };

            ToolStripMenuItem quitItem = new ToolStripMenuItem("Sair");
            quitItem.Click += delegate { ExitApp(); };

            _menu.Items.Add(showItem);
            _menu.Items.Add(managerItem);
            _menu.Items.Add(_gadgetsItem);
            _menu.Items.Add(_topMostItem);
            _menu.Items.Add(_trayItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(folderItem);
            _menu.Items.Add(reloadItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(quitItem);
            _menu.Opening += delegate { RefreshGadgetsMenu(); };

            _tray = new NotifyIcon();
            try
            {
                string ico = Path.Combine(_baseDir, "app.ico");
                _tray.Icon = File.Exists(ico) ? new Icon(ico) : SystemIcons.Application;
            }
            catch (Exception) { _tray.Icon = SystemIcons.Application; }
            _tray.Text = "Sidebar 2026";
            _tray.ContextMenuStrip = _menu;
            _tray.Visible = _showTray;
            _tray.DoubleClick += delegate { ToggleAllVisible(); };
        }

        private void RefreshGadgetsMenu()
        {
            if (_gadgetsItem == null) return;
            _gadgetsItem.DropDownItems.Clear();
            int count = 0;
            foreach (GadgetInfo g in _infos)
            {
                string gid = g.Id;
                ToolStripMenuItem item = new ToolStripMenuItem(g.Name);
                item.Checked = !_hidden.Contains(gid);
                item.Click += delegate { ToggleGadgetHidden(gid); };
                _gadgetsItem.DropDownItems.Add(item);
                count++;
            }
            if (count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem("(nenhum gadget instalado)");
                none.Enabled = false;
                _gadgetsItem.DropDownItems.Add(none);
            }
        }

        public void SetTopMost(bool value)
        {
            _topMost = value;
            if (_topMostItem != null) _topMostItem.Checked = value;
            foreach (GadgetWindowBase f in _forms.Values)
            {
                try { f.TopMost = value; f.SyncTopMost(); } catch (Exception) { }
            }
            SaveConfig();
            BroadcastManagerState();
        }

        private void SetTrayVisible(bool value)
        {
            _showTray = value;
            if (_tray != null) _tray.Visible = value;
            if (_trayItem != null) _trayItem.Checked = value;
            SaveConfig();
            BroadcastManagerState();
            Log("tray " + value);
        }

        /* ---------- opções do gadget ---------- */
        public void OpenSettings(string gadgetId, string url)
        {
            Log("OpenSettings gadget=" + gadgetId + " url=" + url + " env=" + (_env != null));
            GadgetInfo gi = FindInfo(gadgetId);
            if (gi != null && gi.Native == "calendar")
            {
                try
                {
                    using (CalendarSettingsForm form = new CalendarSettingsForm(_calendar))
                    {
                        form.TopMost = _topMost;
                        if (form.ShowDialog() == DialogResult.OK)
                        {
                            ApplyCalendarConfig(gadgetId, form.Config);
                            Log("calendar settings applied zoom=" + form.Config.ClampedScalePercent);
                        }
                    }
                }
                catch (Exception ex) { Log("CalendarSettings EX: " + ex.Message); }
                return;
            }
            if (gi != null && gi.Native == "clock")
            {
                try
                {
                    using (ClockSettingsForm form = new ClockSettingsForm(_clock))
                    {
                        form.TopMost = _topMost;
                        if (form.ShowDialog() == DialogResult.OK)
                        {
                            ApplyClockConfig(gadgetId, form.Config);
                            Log("clock settings applied font=" + form.Config.Font + " transparent=" + form.Config.Transparent);
                        }
                    }
                }
                catch (Exception ex) { Log("ClockSettings EX: " + ex.Message); }
                return;
            }
            if (_env == null) return;
            try
            {
                if (string.IsNullOrEmpty(url))
                    url = "https://app.local/gadgets/" + Uri.EscapeDataString(gadgetId) + "/settings.html";
                if (url.StartsWith("/")) url = "https://app.local" + url;
                else if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                    url = "https://app.local/gadgets/" + Uri.EscapeDataString(gadgetId) + "/" + url.TrimStart('/');

                SettingsForm form = new SettingsForm(_env, url, gadgetId, "Opções — " + gadgetId, _baseDir, _shimJs, delegate(string action)
                {
                    Log("settingsClosed " + gadgetId + " " + action);
                    GadgetWindowBase gf;
                    if (_forms.TryGetValue(gadgetId, out gf)) gf.NotifySettingsClosed(action);
                });
                form.Show();
                form.Activate();
                Log("SettingsForm shown");
            }
            catch (Exception ex)
            {
                Log("OpenSettings EX: " + ex);
                MessageBox.Show("Falha ao abrir as configurações: " + ex.Message, "Sidebar 2026");
            }
        }

        /* ---------- gerenciador de gadgets / menu de contexto ---------- */
        public void OpenManager()
        {
            if (_env == null) return;
            try
            {
                if (_managerForm != null && !_managerForm.IsDisposed)
                {
                    if (!_managerForm.Visible) _managerForm.Show();
                    _managerForm.Activate();
                    _managerForm.SendState();
                    return;
                }
                _managerForm = new ManagerForm(this, _env, _baseDir);
                _managerForm.FormClosed += delegate { _managerForm = null; };
                _managerForm.Show();
                _managerForm.Activate();
                Log("manager opened");
            }
            catch (Exception ex) { Log("OpenManager EX: " + ex.Message); }
        }

        public Dictionary<string, object> BuildManagerState()
        {
            List<object> arr = new List<object>();
            int active = 0;
            foreach (GadgetInfo g in _infos)
            {
                bool isActive = !_hidden.Contains(g.Id);
                if (isActive) active++;
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["id"] = g.Id;
                d["name"] = g.Name;
                d["version"] = Util.GetStr(g.Json, "version", "1.0.0");
                d["description"] = Util.GetStr(g.Json, "description", "");
                d["width"] = g.Width;
                d["height"] = g.Height;
                d["hasSettings"] = g.HasSettings;
                d["active"] = isActive;
                d["folder"] = g.Folder;
                d["base"] = Util.GetStr(g.Json, "base", "");
                arr.Add(d);
            }
            Dictionary<string, object> s = new Dictionary<string, object>();
            s["gadgets"] = arr.ToArray();
            s["topMost"] = _topMost;
            s["tray"] = _showTray;
            s["gadgetsDir"] = Path.Combine(_baseDir, "gadgets");
            s["activeCount"] = active;
            return s;
        }

        public void BroadcastManagerState()
        {
            if (_managerForm != null && !_managerForm.IsDisposed && _managerForm.Visible)
                _managerForm.SendState();
        }

        public void ReloadGadget(string id)
        {
            GadgetWindowBase f;
            if (_forms.TryGetValue(id, out f)) { try { f.Reload(); } catch (Exception) { } }
        }

        public void OpenGadgetsFolder()
        {
            try
            {
                string dir = Path.Combine(_baseDir, "gadgets");
                Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start("explorer.exe", dir);
            }
            catch (Exception) { }
        }

        public void ShowSidebar()
        {
            if (!_showTray) SetTrayVisible(true);
            ShowAllVisible();
            foreach (GadgetWindowBase f in _forms.Values)
            {
                try { if (f.Visible) f.Activate(); } catch (Exception) { }
            }
            BroadcastManagerState();
        }

        public void ShowGadgetMenu(GadgetWindowBase form, GadgetInfo info)
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            ToolStripMenuItem showItem = new ToolStripMenuItem("Mostrar Sidebar 2026");
            showItem.Click += delegate { ShowSidebar(); };
            menu.Items.Add(showItem);

            ToolStripMenuItem managerItem = new ToolStripMenuItem("Gerenciar gadgets...");
            managerItem.Click += delegate { OpenManager(); };
            menu.Items.Add(managerItem);

            menu.Items.Add(new ToolStripSeparator());

            if (info.HasSettings)
            {
                ToolStripMenuItem opt = new ToolStripMenuItem("Opções do gadget");
                opt.Click += delegate { OpenSettings(info.Id, ""); };
                menu.Items.Add(opt);
            }

            ToolStripMenuItem rel = new ToolStripMenuItem("Recarregar gadget");
            rel.Click += delegate { form.Reload(); };
            menu.Items.Add(rel);

            ToolStripMenuItem close = new ToolStripMenuItem("Fechar gadget");
            close.Click += delegate { HideGadget(info.Id); };
            menu.Items.Add(close);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem top = new ToolStripMenuItem("Sempre no topo");
            top.Checked = _topMost;
            top.Click += delegate { SetTopMost(!_topMost); };
            menu.Items.Add(top);

            ToolStripMenuItem folder = new ToolStripMenuItem("Abrir pasta de gadgets");
            folder.Click += delegate { OpenGadgetsFolder(); };
            menu.Items.Add(folder);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem quit = new ToolStripMenuItem("Sair");
            quit.Click += delegate { ExitApp(); };
            menu.Items.Add(quit);

            menu.Show(Cursor.Position);
        }

        /* ---------- segunda execução (mostrar) ---------- */
        private void StartShowListener()
        {
            try
            {
                _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowEventName);
                _showThread = new Thread(delegate()
                {
                    while (true)
                    {
                        try { _showEvent.WaitOne(); } catch (Exception) { break; }
                        try { _sync.BeginInvoke(new Action(OnShowRequested)); } catch (Exception) { }
                    }
                });
                _showThread.IsBackground = true;
                _showThread.Start();
            }
            catch (Exception) { }
        }

        private void OnShowRequested()
        {
            if (!_showTray) SetTrayVisible(true);
            ShowAllVisible();
            BroadcastManagerState();
        }

        /* ---------- saída ---------- */
        public void ExitApp()
        {
            _quitting = true;
            foreach (KeyValuePair<string, GadgetWindowBase> kv in _forms)
            {
                try { if (kv.Value.Visible) _positions[kv.Key] = kv.Value.Location; } catch (Exception) { }
            }
            SaveConfig();
            try
            {
                if (_managerForm != null && !_managerForm.IsDisposed) { _managerForm.Close(); _managerForm.Dispose(); }
            }
            catch (Exception) { }
            try
            {
                if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
            }
            catch (Exception) { }
            List<GadgetWindowBase> forms = new List<GadgetWindowBase>(_forms.Values);
            foreach (GadgetWindowBase f in forms)
            {
                try { f.AllowClose(); f.Close(); } catch (Exception) { }
            }
            ExitThread();
        }
    }
}
