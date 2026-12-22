// ==============================================================================
//  FIT — SPOR SALONU YÖNETİM SİSTEMİ  ·  TEK C# DOSYASI (Program.cs)  ·  v1.2.0
//  ------------------------------------------------------------------------------
//  Bu dosya uygulamanın TAMAMINI içerir: giriş noktası, ayarlar, veritabanı
//  erişimi, tema, kontroller, kayıt sayfaları, mağaza, raporlar, ana pencere.
//  Bölümler yukarıdan aşağıya numaralıdır; Visual Studio / VS Code içinde
//  Ctrl+F ile bölüm başlıklarını aratarak gezinebilirsiniz.
//
//  Veritabanı: FitDB.sql (tek SQL dosyası). Bu dosya exe'nin içine gömülüdür;
//  uygulama 'Veritabanını Kur' düğmesiyle veya 'FIT.exe --install-db' ile
//  FitDB'yi kendisi kurabilir. Uygulama serbest SQL çalıştırmaz, yalnızca
//  veritabanındaki hazır komutları (stored procedure) çağırır.
// ==============================================================================

using System.ComponentModel;
using System.Data;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.SqlClient;

namespace Fit;

// ##############################################################################
//  1) GİRİŞ NOKTASI (Main)
// ##############################################################################

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var culture = new CultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;

        ApplicationConfiguration.Initialize();

        var settings = AppSettings.Load();
        AppSettings.Current = settings;
        Db.ConnectionString = settings.ConnectionString;

        // Komut satırı: FIT.exe --install-db
        // Exe'nin içine gömülü FitDB.sql betiğiyle veritabanını sessizce kurar/günceller.
        if (args.Length >= 1 && args[0].Equals("--install-db", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                DbSetup.Install(settings.ConnectionString, null);
                MessageBox.Show("FitDB veritabanı kuruldu. Artık FIT.exe'yi çalıştırabilirsiniz.",
                    "FIT — Kurulum tamamlandı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("FitDB kurulamadı:\n" + ex.Message +
                    "\n\nSQL Server çalışıyor mu? Sunucu adı için appsettings.json dosyasını düzenleyin.",
                    "FIT — Kurulum hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        Application.Run(new MainForm(settings));
        return 0;
    }
}

// ##############################################################################
//  2) UYGULAMA AYARLARI (appsettings.json)
// ##############################################################################

public sealed class AppSettings
{
    public const string DefaultConnectionString =
        "Server=localhost;Database=FitDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=False;";

    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "appsettings.json");

    public string ConnectionString { get; set; } = DefaultConnectionString;

    [JsonIgnore]
    public static AppSettings Current { get; set; } = new();

    public static AppSettings Load()
    {
        var settings = new AppSettings();
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                if (loaded is not null && !string.IsNullOrWhiteSpace(loaded.ConnectionString))
                    settings = loaded;
            }
        }
        catch
        {
            
        }

        var env = Environment.GetEnvironmentVariable("FIT_CONNECTION");
        if (!string.IsNullOrWhiteSpace(env))
            settings.ConnectionString = env;

        return settings;
    }

    public void Save()
    {
        var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(FilePath, json);
    }
}

// ##############################################################################
//  3) VERİTABANI ERİŞİMİ (yalnızca stored procedure)
// ##############################################################################

public static class Db
{
    public static string ConnectionString { get; set; } = AppSettings.DefaultConnectionString;

    private static void EnsureProcedureName(string procedure)
    {
        if (string.IsNullOrWhiteSpace(procedure))
            throw new ArgumentException("Stored procedure adı boş olamaz.", nameof(procedure));

        foreach (var ch in procedure)
        {
            if (!(char.IsLetterOrDigit(ch) || ch == '_'))
                throw new InvalidOperationException(
                    "Güvenlik kuralı: yalnızca stored procedure çağrılabilir, serbest SQL çalıştırılamaz.");
        }
    }

    private static SqlCommand CreateCommand(SqlConnection connection, string procedure, SqlParameter[] parameters)
    {
        EnsureProcedureName(procedure);
        var cmd = new SqlCommand(procedure, connection)
        {
            CommandType = CommandType.StoredProcedure,
            CommandTimeout = 30
        };
        if (parameters.Length > 0)
            cmd.Parameters.AddRange(parameters);
        return cmd;
    }

    
    public static DataTable Query(string procedure, params SqlParameter[] parameters)
    {
        using var cn = new SqlConnection(ConnectionString);
        using var cmd = CreateCommand(cn, procedure, parameters);
        using var adapter = new SqlDataAdapter(cmd);
        var table = new DataTable();
        adapter.Fill(table);
        return table;
    }

    
    public static void Exec(string procedure, params SqlParameter[] parameters)
    {
        using var cn = new SqlConnection(ConnectionString);
        using var cmd = CreateCommand(cn, procedure, parameters);
        cn.Open();
        cmd.ExecuteNonQuery();
    }

    public static SqlParameter P(string name, object? value) =>
        new(name, value ?? DBNull.Value);
}

// ##############################################################################
//  4) VERİTABANI KURULUMU (exe içine gömülü FitDB.sql)
// ##############################################################################

public static class DbSetup
{
    public const string ScriptResourceName = "FitDB.sql";

    public static bool HasScript =>
        typeof(DbSetup).Assembly.GetManifestResourceInfo(ScriptResourceName) is not null;

    public static string LoadScript()
    {
        using var stream = typeof(DbSetup).Assembly.GetManifestResourceStream(ScriptResourceName)
            ?? throw new InvalidOperationException("Gömülü veritabanı betiği (FitDB.sql) bulunamadı.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Exe'nin içine gömülü FitDB.sql dosyasını sırayla çalıştırır; veritabanı yoksa kurar,
    /// varsa nesneleri CREATE OR ALTER / IF NOT EXISTS mantığıyla günceller.
    /// Veritabanı oluşturma master üzerinden yapılır; kullanıcının bağlantı dizesindeki
    /// sunucu adı, kimlik doğrulama ve sertifika ayarları korunur.
    /// </summary>
    public static void Install(string connectionString, Action<string>? progress = null)
    {
        var script = LoadScript();

        var csb = new SqlConnectionStringBuilder(connectionString);
        csb.InitialCatalog = "master";
        csb.ConnectTimeout = 15;

        using var cn = new SqlConnection(csb.ConnectionString);
        cn.Open();

        var batches = SplitBatches(script);
        var index = 0;
        foreach (var batch in batches)
        {
            index++;
            using var cmd = cn.CreateCommand();
            cmd.CommandText = batch;
            cmd.CommandTimeout = 120;
            cmd.ExecuteNonQuery();
            progress?.Invoke($"{index}/{batches.Count}");
        }
    }

    private static List<string> SplitBatches(string script)
    {
        var batches = new List<string>();
        var current = new StringBuilder();

        foreach (var line in script.Replace("\r\n", "\n").Split('\n'))
        {
            if (line.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase))
            {
                var text = current.ToString().Trim();
                if (text.Length > 0) batches.Add(text);
                current.Clear();
                continue;
            }
            current.AppendLine(line);
        }

        var last = current.ToString().Trim();
        if (last.Length > 0) batches.Add(last);

        return batches;
    }
}

// ##############################################################################
//  5) TEMA (renkler ve fontlar)
// ##############################################################################

public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(8, 12, 17);
    public static readonly Color Sidebar = Color.FromArgb(11, 17, 24);
    public static readonly Color Card = Color.FromArgb(15, 22, 31);
    public static readonly Color CardAlt = Color.FromArgb(20, 29, 39);
    public static readonly Color Input = Color.FromArgb(10, 16, 23);
    public static readonly Color Header = Color.FromArgb(13, 20, 28);
    public static readonly Color Border = Color.FromArgb(31, 44, 58);
    public static readonly Color BorderSoft = Color.FromArgb(24, 35, 47);
    public static readonly Color Text = Color.FromArgb(232, 240, 247);
    public static readonly Color Muted = Color.FromArgb(135, 154, 172);
    public static readonly Color Accent = Color.FromArgb(198, 255, 0);
    public static readonly Color AccentHover = Color.FromArgb(216, 255, 72);
    public static readonly Color AccentDim = Color.FromArgb(35, 48, 13);
    public static readonly Color Green = Color.FromArgb(74, 222, 128);
    public static readonly Color Amber = Color.FromArgb(251, 191, 36);
    public static readonly Color Red = Color.FromArgb(248, 113, 113);
    public static readonly Color Blue = Color.FromArgb(96, 165, 250);
    public static readonly Color Purple = Color.FromArgb(167, 139, 250);

    public static Font F(float size, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI", size, style, GraphicsUnit.Point);

    public static Font Display(float size, FontStyle style = FontStyle.Bold) =>
        new("Bahnschrift", size, style, GraphicsUnit.Point);
}

// ##############################################################################
//  6) ORTAK ARAYÜZ KONTROLLERİ
// ##############################################################################

public static class Ui
{
    private static readonly HashSet<string> DateOnlyColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "DogumTarihi", "BaslangicTarihi", "BitisTarihi", "IseGirisTarihi", "OdemeTarihi"
    };

    public static Label Label(string text, float size = 9.5f, Color? color = null,
        FontStyle style = FontStyle.Regular) => new()
    {
        Text = text,
        AutoSize = true,
        Font = Theme.F(size, style),
        ForeColor = color ?? Theme.Text,
        BackColor = Color.Transparent,
        UseMnemonic = false
    };

    public static TextBox Input(string? placeholder = null, bool multiline = false) => new()
    {
        PlaceholderText = placeholder ?? string.Empty,
        BackColor = Theme.Input,
        ForeColor = Theme.Text,
        BorderStyle = BorderStyle.FixedSingle,
        Font = Theme.F(10),
        Multiline = multiline,
        AutoSize = false,
        Height = multiline ? 62 : 32
    };

    public static ComboBox Combo()
    {
        var combo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.F(10),
            Height = 32,
            IntegralHeight = false,
            DropDownHeight = 260,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 24
        };

        
        combo.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            var source = combo;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool focused = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;

            using var back = new SolidBrush(selected && !focused ? Theme.AccentDim : Theme.Input);
            e.Graphics.FillRectangle(back, e.Bounds);

            var text = source.GetItemText(source.Items[e.Index]);
            var color = selected && !focused ? Theme.Accent
                      : focused ? Theme.Text
                      : e.ForeColor;
            TextRenderer.DrawText(e.Graphics, text, source.Font,
                new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height),
                color, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };

        return combo;
    }

    public static Button PrimaryButton(string text, int width = 130)
    {
        var b = new Button
        {
            Text = text,
            Width = width,
            Height = 38,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Accent,
            ForeColor = Color.FromArgb(10, 14, 10),
            Font = Theme.F(10, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            TabStop = true
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Theme.AccentHover;
        b.FlatAppearance.MouseDownBackColor = Color.FromArgb(170, 220, 0);
        return b;
    }

    public static Button GhostButton(string text, int width = 110)
    {
        var b = new Button
        {
            Text = text,
            Width = width,
            Height = 38,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.CardAlt,
            ForeColor = Theme.Text,
            Font = Theme.F(9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Theme.Border;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 43, 56);
        return b;
    }

    public static Button DangerButton(string text, int width = 110)
    {
        var b = new Button
        {
            Text = text,
            Width = width,
            Height = 38,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(40, 18, 22),
            ForeColor = Theme.Red,
            Font = Theme.F(9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Color.FromArgb(80, 36, 44);
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(70, 28, 36);
        return b;
    }

    public static DataGridView Grid()
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = Theme.Card,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
            EnableHeadersVisualStyles = false,
            GridColor = Theme.BorderSoft,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 42,
            Font = Theme.F(9.5f),
            ShowCellToolTips = true,
            StandardTab = true
        };

        g.RowTemplate.Height = 40;

        g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.Header,
            ForeColor = Theme.Muted,
            Font = Theme.F(8.5f, FontStyle.Bold),
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 4, 0),
            SelectionBackColor = Theme.Header,
            SelectionForeColor = Theme.Muted,
            WrapMode = DataGridViewTriState.False
        };

        g.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            SelectionBackColor = Color.FromArgb(28, 42, 26),
            SelectionForeColor = Theme.Text,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 4, 0),
            WrapMode = DataGridViewTriState.False,
            NullValue = "—"
        };

        g.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(13, 19, 27),
            ForeColor = Theme.Text,
            SelectionBackColor = Color.FromArgb(28, 42, 26),
            SelectionForeColor = Theme.Text,
            Padding = new Padding(10, 0, 4, 0)
        };

        g.DataBindingComplete += (_, _) => ApplyFormats(g);

        g.DataError += (_, e) => e.ThrowException = false;

        g.CellFormatting += (_, e) =>
        {
            if (e.Value is TimeSpan ts && e.ColumnIndex >= 0)
            {
                e.Value = ts.ToString(@"hh\:mm");
                e.FormattingApplied = true;
            }
        };

        return g;
    }

    
    public static void SetWeights(DataGridView grid, params (string Column, float Weight)[] weights)
    {
        var map = new Dictionary<string, float>(weights.Length);
        foreach (var (column, weight) in weights)
            map[column] = weight;
        SetWeights(grid, map);
    }

    public static void SetWeights(DataGridView grid, IReadOnlyDictionary<string, float> weights)
    {
        if (weights.Count == 0) return;

        
        var order = grid.Columns.Cast<DataGridViewColumn>().ToList();
        foreach (var column in order)
            if (weights.TryGetValue(column.Name, out var weight) && weight > 0)
                column.FillWeight = weight;

        for (int i = 0; i < order.Count; i++)
            if (order[i].DisplayIndex != i)
                order[i].DisplayIndex = i;
    }

    
    public static DataTable NormalizeForDisplay(DataTable source)
    {
        bool hasBoolean = false;
        foreach (DataColumn column in source.Columns)
            if (column.DataType == typeof(bool)) { hasBoolean = true; break; }
        if (!hasBoolean) return source;

        var clone = source.Clone();
        foreach (DataColumn column in clone.Columns)
            if (column.DataType == typeof(bool))
                column.DataType = typeof(string);

        foreach (DataRow sourceRow in source.Rows)
        {
            var targetRow = clone.NewRow();
            foreach (DataColumn column in source.Columns)
            {
                var value = sourceRow[column.ColumnName];
                if (column.DataType == typeof(bool) && value is bool flag)
                    targetRow[column.ColumnName] = flag ? "Evet" : "Hayır";
                else
                    targetRow[column.ColumnName] = value;
            }
            clone.Rows.Add(targetRow);
        }
        return clone;
    }

    public static void ApplyFormats(DataGridView grid)
    {
        foreach (DataGridViewColumn col in grid.Columns)
        {
            var name = col.DataPropertyName;
            if (col.ValueType == typeof(DateTime))
                col.DefaultCellStyle.Format = DateOnlyColumns.Contains(name) ? "dd.MM.yyyy" : "dd.MM.yyyy HH:mm";
            else if (col.ValueType == typeof(decimal) || col.ValueType == typeof(double) || col.ValueType == typeof(float))
                col.DefaultCellStyle.Format = "N2";
            else if (col.ValueType == typeof(int) && (name.EndsWith("ID", StringComparison.Ordinal)))
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
    }

    public static void ApplyHeaders(DataGridView grid, IReadOnlyDictionary<string, string> map)
    {
        foreach (DataGridViewColumn col in grid.Columns)
            if (map.TryGetValue(col.DataPropertyName, out var header))
                col.HeaderText = header;
    }

    public static Panel Card(int padding = 18) => new()
    {
        BackColor = Theme.Card,
        Padding = new Padding(padding),
        Dock = DockStyle.Fill,
        Margin = new Padding(0)
    };

    public static string FriendlyError(Exception ex)
    {
        if (ex is SqlException sql)
        {
            return sql.Number switch
            {
                2627 or 2601 => "Bu kayıt zaten mevcut. Tekrar eden bir değer girdiniz (telefon, plan adı vb.).",
                547 => "İlişkili kayıtlar nedeniyle bu işlem yapılamaz. Önce bağlı kayıtları kontrol edin.",
                4060 or 18456 => "SQL Server'a bağlanılamadı. Sunucu adını ve kullanıcı yetkisini kontrol edin.",
                _ => sql.Message
            };
        }

        if (ex is InvalidOperationException or ArgumentException)
            return ex.Message;

        if (ex.InnerException is not null)
            return FriendlyError(ex.InnerException);

        return ex.Message;
    }

    public static void ShowError(IWin32Window? owner, Exception ex)
    {
        MessageBox.Show(owner, FriendlyError(ex), "İşlem Tamamlanamadı",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    
    public static string? ReadEmbedded(string endsWith)
    {
        var asm = Assembly.GetExecutingAssembly();
        var name = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(endsWith, StringComparison.OrdinalIgnoreCase));
        if (name is null) return null;
        using var stream = asm.GetManifestResourceStream(name);
        if (stream is null) return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

// ##############################################################################
//  7) ÖZEL KONTROLLER
//  DarkDatePicker — koyu tema tarih seçici
// ##############################################################################

public sealed class DarkDatePicker : UserControl
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private static readonly string[] Formats = { "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy" };

    private readonly TextBox _text = new();
    private readonly Button _button = new();
    private readonly MonthCalendar _calendar = new();
    private readonly ToolStripDropDown _dropDown = new();

    public event EventHandler? ValueChanged;

    public DarkDatePicker()
    {
        BackColor = Theme.Input;
        BorderStyle = BorderStyle.FixedSingle;
        Height = 32;
        Padding = new Padding(0);
        Margin = new Padding(0);

        _text.BorderStyle = BorderStyle.None;
        _text.BackColor = Theme.Input;
        _text.ForeColor = Theme.Text;
        _text.Font = Theme.F(10);
        _text.Dock = DockStyle.Fill;
        _text.PlaceholderText = "gg.aa.yyyy";
        _text.Margin = new Padding(0);
        _text.TextChanged += (_, _) => ValueChanged?.Invoke(this, EventArgs.Empty);
        _text.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Down)
            {
                OpenCalendar();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        };

        _button.Dock = DockStyle.Right;
        _button.Width = 30;
        _button.FlatStyle = FlatStyle.Flat;
        _button.FlatAppearance.BorderSize = 0;
        _button.BackColor = Theme.CardAlt;
        _button.ForeColor = Theme.Muted;
        _button.Text = "▾";
        _button.Font = Theme.F(9, FontStyle.Bold);
        _button.Cursor = Cursors.Hand;
        _button.TabStop = false;
        _button.Click += (_, _) => OpenCalendar();

        _calendar.BackColor = Theme.Card;
        _calendar.ForeColor = Theme.Text;
        _calendar.TitleBackColor = Theme.AccentDim;
        _calendar.TitleForeColor = Theme.Accent;
        _calendar.TrailingForeColor = Color.FromArgb(80, 96, 112);
        _calendar.MaxSelectionCount = 1;
        _calendar.DateSelected += (_, e) =>
        {
            SetValueCore(e.Start.Date);
            _dropDown.Close();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        };

        var host = new ToolStripControlHost(_calendar)
        {
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            AutoSize = true
        };
        _dropDown.Padding = Padding.Empty;
        _dropDown.BackColor = Theme.Card;
        _dropDown.Items.Add(host);

        Controls.Add(_text);
        Controls.Add(_button);
    }

    public bool HasText => !string.IsNullOrWhiteSpace(_text.Text);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DateTime? Value
    {
        get
        {
            if (!HasText) return null;
            return DateTime.TryParseExact(_text.Text.Trim(), Formats, Tr, DateTimeStyles.None, out var date)
                ? date.Date
                : null;
        }
        set => SetValueCore(value);
    }

    public void SetValueCore(DateTime? value)
    {
        _text.Text = value.HasValue ? value.Value.ToString("dd.MM.yyyy", Tr) : string.Empty;
        if (value.HasValue) _calendar.SetDate(value.Value);
    }

    public new void Focus() => _text.Focus();

    private void OpenCalendar()
    {
        _calendar.SetDate(Value ?? DateTime.Today);
        _dropDown.Show(this, new Point(0, Height + 1));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _dropDown.Dispose();
        base.Dispose(disposing);
    }
}

// ------------------------------------------------------------------------------
//  NavButton — sol menü düğmesi
// ------------------------------------------------------------------------------

public sealed class NavButton : Button
{
    private bool _active;
    private bool _hover;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Active
    {
        get => _active;
        set { _active = value; Invalidate(); }
    }

    public NavButton(string text)
    {
        Text = text;
        Height = 46;
        Dock = DockStyle.Fill;
        Margin = new Padding(0);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        FlatAppearance.MouseOverBackColor = Theme.Sidebar;
        FlatAppearance.MouseDownBackColor = Theme.Sidebar;
        BackColor = Theme.Sidebar;
        ForeColor = Theme.Muted;
        Font = Theme.F(10);
        Cursor = Cursors.Hand;
        TabStop = true;
        UseMnemonic = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var bg = _active ? Color.FromArgb(23, 33, 17)
               : _hover ? Color.FromArgb(18, 27, 37)
               : Theme.Sidebar;
        using (var brush = new SolidBrush(bg))
            g.FillRectangle(brush, ClientRectangle);

        if (_active)
        {
            using var bar = new SolidBrush(Theme.Accent);
            g.FillRectangle(bar, 0, 11, 3, Height - 22);
        }

        using var font = _active ? Theme.F(10f, FontStyle.Bold) : Theme.F(10f);
        var color = _active ? Theme.Accent : _hover ? Theme.Text : Theme.Muted;
        TextRenderer.DrawText(g, Text, font, new Rectangle(24, 0, Width - 30, Height), color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }
}

// ------------------------------------------------------------------------------
//  RevenueChart — aylık gelir grafiği
// ------------------------------------------------------------------------------

public sealed class RevenueChart : Control
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private List<(string Label, decimal Value)> _data = new();

    public RevenueChart()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = Theme.F(8.5f);
    }

    public void SetData(List<(string Label, decimal Value)> data)
    {
        _data = data;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        if (Width < 120 || Height < 100) return;

        var area = new Rectangle(56, 26, Width - 76, Height - 60);
        if (area.Width <= 10 || area.Height <= 10) return;

        if (_data.Count == 0)
        {
            TextRenderer.DrawText(g, "Bu dönem için gelir kaydı bulunamadı.", Font, ClientRectangle,
                Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        decimal max = _data.Max(x => x.Value);
        if (max <= 0) max = 1;
        decimal niceMax = NiceCeil(max);

        const int lines = 4;
        using var gridPen = new Pen(Theme.BorderSoft, 1f) { DashStyle = DashStyle.Dash };
        for (int i = 0; i <= lines; i++)
        {
            float y = area.Bottom - area.Height * i / (float)lines;
            g.DrawLine(gridPen, area.Left, y, area.Right, y);

            decimal val = niceMax * i / lines;
            string text = val >= 1000 ? (val / 1000m).ToString("0.#", Tr) + "k" : val.ToString("0", Tr);
            TextRenderer.DrawText(g, text, Font, new Rectangle(0, (int)y - 9, area.Left - 10, 18),
                Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }

        int count = _data.Count;
        float slot = area.Width / (float)count;
        float barWidth = Math.Min(52f, Math.Max(14f, slot * 0.46f));

        for (int i = 0; i < count; i++)
        {
            var (label, value) = _data[i];
            float height = Math.Max(3f, (float)(value / niceMax) * area.Height);
            float x = area.Left + slot * i + (slot - barWidth) / 2f;
            float y = area.Bottom - height;

            var rect = new RectangleF(x, y, barWidth, height);
            using (var path = RoundedRect(rect, 5f))
            using (var brush = new LinearGradientBrush(
                       new RectangleF(x, y, barWidth, Math.Max(height, 1f)),
                       Theme.Accent, Color.FromArgb(74, 130, 36), LinearGradientMode.Vertical))
            {
                g.FillPath(brush, path);
            }

            TextRenderer.DrawText(g, value.ToString("N0", Tr), Theme.F(8f, FontStyle.Bold),
                new Rectangle((int)(x - 24), (int)y - 21, (int)barWidth + 48, 18),
                Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            TextRenderer.DrawText(g, label, Font,
                new Rectangle((int)(area.Left + slot * i), area.Bottom + 9, (int)slot, 18),
                Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    private static decimal NiceCeil(decimal value)
    {
        double exponent = Math.Floor(Math.Log10((double)value));
        double fraction = (double)value / Math.Pow(10, exponent);
        double nice = fraction <= 1 ? 1
                   : fraction <= 2 ? 2
                   : fraction <= 2.5 ? 2.5
                   : fraction <= 5 ? 5
                   : 10;
        return (decimal)(nice * Math.Pow(10, exponent));
    }

    private static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float diameter = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        if (diameter <= 0) diameter = 1;

        path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}

// ------------------------------------------------------------------------------
//  StatCard — genel bakış istatistik kartı
// ------------------------------------------------------------------------------

public sealed class StatCard : Panel
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private readonly Label _value;
    private readonly Label _sub;

    public StatCard(string title, Color accent)
    {
        Dock = DockStyle.Fill;
        BackColor = Theme.Card;
        Padding = new Padding(16, 12, 16, 8);
        Margin = new Padding(0, 0, 16, 0);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Theme.Card,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 4));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var bar = new Panel { Dock = DockStyle.Fill, BackColor = accent, Margin = new Padding(0, 0, 0, 0) };
        var lblTitle = new Label
        {
            Text = title.ToUpper(Tr),
            Dock = DockStyle.Fill,
            Font = Theme.F(8.5f, FontStyle.Bold),
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(0, 4, 0, 0),
            UseMnemonic = false
        };
        _value = new Label
        {
            Text = "—",
            Dock = DockStyle.Fill,
            Font = Theme.Display(22, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 0, 0, 0),
            UseMnemonic = false
        };
        _sub = new Label
        {
            Text = "",
            Dock = DockStyle.Fill,
            Font = Theme.F(8.5f),
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.TopLeft,
            Margin = new Padding(0, 2, 0, 0),
            UseMnemonic = false
        };

        layout.Controls.Add(bar, 0, 0);
        layout.Controls.Add(lblTitle, 0, 1);
        layout.Controls.Add(_value, 0, 2);
        layout.Controls.Add(_sub, 0, 3);
        Controls.Add(layout);
    }

    public void SetValue(string value, string subtitle)
    {
        _value.Text = value;
        _sub.Text = subtitle;
    }
}

// ##############################################################################
//  8) KAYIT SAYFALARI (ortak CrudPage + sayfa tarifleri)
// ##############################################################################

public interface IRefreshable
{
    void RefreshData();
}

// ------------------------------------------------------------------------------
//  CrudConfig — sayfa tarifi şablonları
// ------------------------------------------------------------------------------

public enum FieldKind
{
    Text,
    Multiline,
    Number,
    Money,
    Date,
    Time,
    Bool,
    Combo
}


public sealed class FieldDef
{
    public required string Column { get; init; }
    public required string Label { get; init; }
    public FieldKind Kind { get; init; } = FieldKind.Text;
    public bool Required { get; init; }
    public string[]? Items { get; init; }
    public string? ComboSp { get; init; }
    public string? ComboValue { get; init; }
    public string? ComboDisplay { get; init; }
    public decimal Min { get; init; }
    public decimal Max { get; init; } = 1_000_000m;
    public int Decimals { get; init; }
    public decimal Increment { get; init; } = 1m;
    public object? Default { get; init; }
    public bool DefaultToday { get; init; }
    public string? Placeholder { get; init; }
}


public sealed class CrudConfig
{
    public required string Title { get; init; }
    public required string EntityName { get; init; }
    public required string KeyColumn { get; init; }
    public required string ListSp { get; init; }
    public required string InsertSp { get; init; }
    public required string UpdateSp { get; init; }
    public required string DeleteSp { get; init; }
    public required FieldDef[] Fields { get; init; }
    public string SearchParameter { get; init; } = "@Arama";
    public string NewButtonText { get; init; } = "Yeni Kayıt";
    public string? DeletePrompt { get; init; }
    
    public string? SoftDeleteColumn { get; init; }
    public string? SoftDeleteMessage { get; init; }
    public Dictionary<string, string> Headers { get; init; } = new();
    public HashSet<string> HiddenColumns { get; init; } = new();
    
    public Dictionary<string, float> Weights { get; init; } = new();
}

// ------------------------------------------------------------------------------
//  CrudConfigs — 9 kayıt sayfasının alanları, komutları, başlıkları
// ------------------------------------------------------------------------------

public static class CrudConfigs
{
    public static CrudConfig Uyeler() => new()
    {
        Title = "Üyeler",
        EntityName = "üye",
        KeyColumn = "UyeID",
        ListSp = "sp_Uye_Listele",
        InsertSp = "sp_Uye_Ekle",
        UpdateSp = "sp_Uye_Guncelle",
        DeleteSp = "sp_Uye_Sil",
        DeletePrompt = "Bu üyeyi silmek istediğinize emin misiniz?\n\nÜyeye bağlı üyelikler, ödemeler ve ders kayıtları da silinir.",
        Fields = new[]
        {
            new FieldDef { Column = "Ad", Label = "Ad", Required = true, Placeholder = "Örn. Ayşe" },
            new FieldDef { Column = "Soyad", Label = "Soyad", Required = true, Placeholder = "Örn. Yılmaz" },
            new FieldDef { Column = "Telefon", Label = "Telefon", Required = true, Placeholder = "05xx xxx xx xx" },
            new FieldDef { Column = "Email", Label = "E-posta", Placeholder = "ornek@eposta.com" },
            new FieldDef { Column = "DogumTarihi", Label = "Doğum Tarihi", Kind = FieldKind.Date },
            new FieldDef
            {
                Column = "Cinsiyet", Label = "Cinsiyet", Kind = FieldKind.Combo, Required = true,
                Items = new[] { "Kadın", "Erkek", "Belirtilmedi" }, Default = "Belirtilmedi"
            },
            new FieldDef { Column = "Aktif", Label = "Aktif üye", Kind = FieldKind.Bool, Default = true }
        },
        Headers = new()
        {
            ["UyeID"] = "No", ["Ad"] = "Ad", ["Soyad"] = "Soyad", ["Telefon"] = "Telefon",
            ["Email"] = "E-posta", ["DogumTarihi"] = "Doğum Tarihi", ["Cinsiyet"] = "Cinsiyet",
            ["KayitTarihi"] = "Kayıt Tarihi", ["Aktif"] = "Aktif"
        },
        HiddenColumns = new() { "AdSoyad", "KayitTarihi" },
        Weights = new()
        {
            ["UyeID"] = 7, ["Ad"] = 12, ["Soyad"] = 13, ["Telefon"] = 14,
            ["Email"] = 22, ["DogumTarihi"] = 16, ["Cinsiyet"] = 12, ["Aktif"] = 8
        }
    };

    public static CrudConfig Planlar() => new()
    {
        Title = "Üyelik Planları",
        EntityName = "plan",
        KeyColumn = "PlanID",
        ListSp = "sp_Plan_Listele",
        InsertSp = "sp_Plan_Ekle",
        UpdateSp = "sp_Plan_Guncelle",
        DeleteSp = "sp_Plan_Sil",
        NewButtonText = "Yeni Plan",
        DeletePrompt = "Bu üyelik planını silmek istediğinize emin misiniz?",
        Fields = new[]
        {
            new FieldDef { Column = "PlanAdi", Label = "Plan Adı", Required = true, Placeholder = "Örn. 3 Aylık" },
            new FieldDef { Column = "SureAy", Label = "Süre (Ay)", Kind = FieldKind.Number, Min = 1, Max = 36, Default = 1 },
            new FieldDef { Column = "Fiyat", Label = "Fiyat (₺)", Kind = FieldKind.Money, Min = 0, Max = 1_000_000, Increment = 100, Default = 1200m },
            new FieldDef { Column = "Aciklama", Label = "Açıklama", Kind = FieldKind.Multiline, Placeholder = "Plan avantajları..." },
            new FieldDef { Column = "Aktif", Label = "Aktif plan", Kind = FieldKind.Bool, Default = true }
        },
        Headers = new()
        {
            ["PlanID"] = "No", ["PlanAdi"] = "Plan Adı", ["SureAy"] = "Süre (Ay)", ["Fiyat"] = "Fiyat",
            ["Aciklama"] = "Açıklama", ["Aktif"] = "Aktif"
        },
        Weights = new() { ["PlanID"] = 7, ["PlanAdi"] = 20, ["SureAy"] = 11, ["Fiyat"] = 14, ["Aciklama"] = 37, ["Aktif"] = 9 }
    };

    public static CrudConfig Egitmenler() => new()
    {
        Title = "Eğitmenler",
        EntityName = "eğitmen",
        KeyColumn = "EgitmenID",
        ListSp = "sp_Egitmen_Listele",
        InsertSp = "sp_Egitmen_Ekle",
        UpdateSp = "sp_Egitmen_Guncelle",
        DeleteSp = "sp_Egitmen_Sil",
        NewButtonText = "Yeni Eğitmen",
        DeletePrompt = "Bu eğitmeni silmek istediğinize emin misiniz?",
        Fields = new[]
        {
            new FieldDef { Column = "Ad", Label = "Ad", Required = true, Placeholder = "Örn. Melis" },
            new FieldDef { Column = "Soyad", Label = "Soyad", Required = true, Placeholder = "Örn. Doğan" },
            new FieldDef { Column = "Uzmanlik", Label = "Uzmanlık", Required = true, Placeholder = "Örn. Yoga & Pilates" },
            new FieldDef { Column = "Telefon", Label = "Telefon", Placeholder = "05xx xxx xx xx" },
            new FieldDef { Column = "Maas", Label = "Maaş (₺)", Kind = FieldKind.Money, Min = 0, Max = 1_000_000, Increment = 1000, Default = 36000m },
            new FieldDef { Column = "IseGirisTarihi", Label = "İşe Giriş Tarihi", Kind = FieldKind.Date, DefaultToday = true, Required = true },
            new FieldDef { Column = "Aktif", Label = "Aktif eğitmen", Kind = FieldKind.Bool, Default = true }
        },
        Headers = new()
        {
            ["EgitmenID"] = "No", ["Ad"] = "Ad", ["Soyad"] = "Soyad", ["Uzmanlik"] = "Uzmanlık",
            ["Telefon"] = "Telefon", ["Maas"] = "Maaş", ["IseGirisTarihi"] = "İşe Giriş", ["Aktif"] = "Aktif"
        },
        HiddenColumns = new() { "AdSoyad" },
        Weights = new()
        {
            ["EgitmenID"] = 6, ["Ad"] = 11, ["Soyad"] = 12, ["Uzmanlik"] = 21,
            ["Telefon"] = 15, ["Maas"] = 11, ["IseGirisTarihi"] = 14, ["Aktif"] = 8
        }
    };

    public static CrudConfig Dersler() => new()
    {
        Title = "Dersler",
        EntityName = "ders",
        KeyColumn = "DersID",
        ListSp = "sp_Ders_Listele",
        InsertSp = "sp_Ders_Ekle",
        UpdateSp = "sp_Ders_Guncelle",
        DeleteSp = "sp_Ders_Sil",
        NewButtonText = "Yeni Ders",
        DeletePrompt = "Bu dersi silmek istediğinize emin misiniz?\n\nKayıtlı üyesi olan dersler silinmez, pasife alınır (INSTEAD OF DELETE trigger).",
        SoftDeleteColumn = "Aktif",
        SoftDeleteMessage = "Dersin kayıtlı üyeleri olduğu için silinmedi; pasife alındı (Aktif = Hayır).",
        Fields = new[]
        {
            new FieldDef { Column = "DersAdi", Label = "Ders Adı", Required = true, Placeholder = "Örn. Pilates" },
            new FieldDef
            {
                Column = "EgitmenID", Label = "Eğitmen", Kind = FieldKind.Combo, Required = true,
                ComboSp = "sp_Egitmen_Kombo", ComboValue = "EgitmenID", ComboDisplay = "Etiket"
            },
            new FieldDef { Column = "Salon", Label = "Salon", Required = true, Placeholder = "Örn. Stüdyo", Default = "Salon A" },
            new FieldDef { Column = "Kapasite", Label = "Kapasite", Kind = FieldKind.Number, Min = 1, Max = 100, Default = 12 },
            new FieldDef
            {
                Column = "Gun", Label = "Gün", Kind = FieldKind.Combo, Required = true,
                Items = new[] { "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi", "Pazar" },
                Default = "Pazartesi"
            },
            new FieldDef { Column = "BaslangicSaati", Label = "Başlangıç Saati (SS:DD)", Kind = FieldKind.Time, Required = true, Default = "18:30" },
            new FieldDef { Column = "SureDk", Label = "Süre (Dakika)", Kind = FieldKind.Number, Min = 15, Max = 180, Increment = 5, Default = 60 },
            new FieldDef { Column = "Aktif", Label = "Aktif ders", Kind = FieldKind.Bool, Default = true }
        },
        Headers = new()
        {
            ["DersID"] = "No", ["DersAdi"] = "Ders", ["EgitmenAdSoyad"] = "Eğitmen", ["Salon"] = "Salon",
            ["Kapasite"] = "Kapasite", ["Gun"] = "Gün", ["BaslangicSaati"] = "Saat", ["SureDk"] = "Süre",
            ["Aktif"] = "Aktif", ["Kayitli"] = "Kayıtlı"
        },
        HiddenColumns = new() { "EgitmenID" },
        Weights = new()
        {
            ["DersID"] = 6, ["DersAdi"] = 20, ["EgitmenAdSoyad"] = 19, ["Salon"] = 11, ["Kapasite"] = 13,
            ["Gun"] = 11, ["BaslangicSaati"] = 9, ["SureDk"] = 9, ["Aktif"] = 8, ["Kayitli"] = 10
        }
    };

    public static CrudConfig Uyelikler() => new()
    {
        Title = "Üyelikler",
        EntityName = "üyelik",
        KeyColumn = "UyelikID",
        ListSp = "sp_Uyelik_Listele",
        InsertSp = "sp_Uyelik_Ekle",
        UpdateSp = "sp_Uyelik_Guncelle",
        DeleteSp = "sp_Uyelik_Sil",
        NewButtonText = "Yeni Üyelik",
        DeletePrompt = "Bu üyeliği silmek istediğinize emin misiniz?\n\nÜyeliğe bağlı tüm ödeme kayıtları da silinir.",
        Fields = new[]
        {
            new FieldDef
            {
                Column = "UyeID", Label = "Üye", Kind = FieldKind.Combo, Required = true,
                ComboSp = "sp_Uye_Kombo", ComboValue = "UyeID", ComboDisplay = "AdSoyad"
            },
            new FieldDef
            {
                Column = "PlanID", Label = "Üyelik Planı", Kind = FieldKind.Combo, Required = true,
                ComboSp = "sp_Plan_Kombo", ComboValue = "PlanID", ComboDisplay = "Etiket"
            },
            new FieldDef { Column = "BaslangicTarihi", Label = "Başlangıç Tarihi", Kind = FieldKind.Date, DefaultToday = true, Required = true },
            new FieldDef
            {
                Column = "Durum", Label = "Durum", Kind = FieldKind.Combo, Required = true,
                Items = new[] { "Aktif", "Beklemede", "İptal", "Süresi Doldu" }, Default = "Aktif"
            }
        },
        Headers = new()
        {
            ["UyelikID"] = "No", ["UyeAdSoyad"] = "Üye", ["PlanAdi"] = "Plan", ["BaslangicTarihi"] = "Başlangıç",
            ["BitisTarihi"] = "Bitiş", ["Durum"] = "Durum", ["KalanGun"] = "Kalan Gün"
        },
        HiddenColumns = new() { "UyeID", "PlanID" },
        Weights = new()
        {
            ["UyelikID"] = 7, ["UyeAdSoyad"] = 24, ["PlanAdi"] = 16, ["BaslangicTarihi"] = 15,
            ["BitisTarihi"] = 14, ["Durum"] = 13, ["KalanGun"] = 11
        }
    };

    public static CrudConfig Odemeler() => new()
    {
        Title = "Ödemeler",
        EntityName = "ödeme",
        KeyColumn = "OdemeID",
        ListSp = "sp_Odeme_Listele",
        InsertSp = "sp_Odeme_Ekle",
        UpdateSp = "sp_Odeme_Guncelle",
        DeleteSp = "sp_Odeme_Sil",
        NewButtonText = "Yeni Ödeme",
        DeletePrompt = "Bu ödeme kaydını silmek istediğinize emin misiniz?",
        Fields = new[]
        {
            new FieldDef
            {
                Column = "UyelikID", Label = "Üyelik", Kind = FieldKind.Combo, Required = true,
                ComboSp = "sp_Uyelik_Kombo", ComboValue = "UyelikID", ComboDisplay = "Etiket"
            },
            new FieldDef { Column = "Tutar", Label = "Tutar (₺)", Kind = FieldKind.Money, Min = 1, Max = 1_000_000, Increment = 50, Default = 1200m, Required = true },
            new FieldDef { Column = "OdemeTarihi", Label = "Ödeme Tarihi", Kind = FieldKind.Date, DefaultToday = true, Required = true },
            new FieldDef
            {
                Column = "OdemeYontemi", Label = "Ödeme Yöntemi", Kind = FieldKind.Combo, Required = true,
                Items = new[] { "Nakit", "Kredi Kartı", "Havale", "Online" }, Default = "Kredi Kartı"
            },
            new FieldDef { Column = "Aciklama", Label = "Açıklama", Placeholder = "Örn. Aylık üyelik ödemesi" }
        },
        Headers = new()
        {
            ["OdemeID"] = "No", ["UyeAdSoyad"] = "Üye", ["PlanAdi"] = "Plan", ["Tutar"] = "Tutar",
            ["OdemeTarihi"] = "Ödeme Tarihi", ["OdemeYontemi"] = "Yöntem", ["Aciklama"] = "Açıklama"
        },
        HiddenColumns = new() { "UyelikID" },
        Weights = new()
        {
            ["OdemeID"] = 6, ["UyeAdSoyad"] = 20, ["PlanAdi"] = 13, ["Tutar"] = 12,
            ["OdemeTarihi"] = 16, ["OdemeYontemi"] = 15, ["Aciklama"] = 20
        }
    };

    public static CrudConfig Kayitlar() => new()
    {
        Title = "Ders Kayıtları",
        EntityName = "ders kaydı",
        KeyColumn = "KayitID",
        ListSp = "sp_Kayit_Listele",
        InsertSp = "sp_Kayit_Ekle",
        UpdateSp = "sp_Kayit_Guncelle",
        DeleteSp = "sp_Kayit_Sil",
        NewButtonText = "Yeni Kayıt",
        DeletePrompt = "Bu ders kaydını silmek istediğinize emin misiniz?",
        Fields = new[]
        {
            new FieldDef
            {
                Column = "UyeID", Label = "Üye", Kind = FieldKind.Combo, Required = true,
                ComboSp = "sp_Uye_Kombo", ComboValue = "UyeID", ComboDisplay = "AdSoyad"
            },
            new FieldDef
            {
                Column = "DersID", Label = "Ders", Kind = FieldKind.Combo, Required = true,
                ComboSp = "sp_Ders_Kombo", ComboValue = "DersID", ComboDisplay = "Etiket"
            }
        },
        Headers = new()
        {
            ["KayitID"] = "No", ["UyeAdSoyad"] = "Üye", ["DersAdi"] = "Ders", ["Gun"] = "Gün",
            ["BaslangicSaati"] = "Saat", ["KayitTarihi"] = "Kayıt Tarihi"
        },
        HiddenColumns = new() { "UyeID", "DersID" },
        Weights = new()
        {
            ["KayitID"] = 8, ["UyeAdSoyad"] = 25, ["DersAdi"] = 22, ["Gun"] = 15,
            ["BaslangicSaati"] = 12, ["KayitTarihi"] = 18
        }
    };

    public static CrudConfig Supplementler() => new()
    {
        Title = "Mağaza Ürünleri",
        EntityName = "ürün",
        KeyColumn = "SupplementID",
        ListSp = "sp_Supplement_Listele",
        InsertSp = "sp_Supplement_Ekle",
        UpdateSp = "sp_Supplement_Guncelle",
        DeleteSp = "sp_Supplement_Sil",
        NewButtonText = "Yeni Ürün",
        DeletePrompt = "Bu supplement ürününü silmek istediğinize emin misiniz?\n\nSatışı olan ürünler silinmez, pasife alınır (INSTEAD OF DELETE trigger).",
        SoftDeleteColumn = "Aktif",
        SoftDeleteMessage = "Ürünün mağaza satışları olduğu için silinmedi; pasife alındı (Aktif = Hayır).",
        Fields = new[]
        {
            new FieldDef { Column = "Ad", Label = "Ürün Adı", Required = true, Placeholder = "Örn. Whey Protein 2280 g" },
            new FieldDef { Column = "Marka", Label = "Marka", Required = true, Placeholder = "Örn. Hardline" },
            new FieldDef
            {
                Column = "Kategori", Label = "Kategori", Kind = FieldKind.Combo, Required = true,
                Items = new[] { "Protein", "Kreatin", "Amino Asit", "Vitamin", "Pre-Workout", "Yağ Yakıcı", "Enerji Barı" },
                Default = "Protein"
            },
            new FieldDef { Column = "Miktar", Label = "Miktar (g / ml / adet)", Kind = FieldKind.Number, Min = 10, Max = 10000, Increment = 10, Default = 500 },
            new FieldDef { Column = "Fiyat", Label = "Fiyat (₺)", Kind = FieldKind.Money, Min = 1, Max = 1_000_000, Increment = 50, Default = 500m, Required = true },
            new FieldDef { Column = "Stok", Label = "Stok Adedi", Kind = FieldKind.Number, Min = 0, Max = 100000, Increment = 1, Default = 10 },
            new FieldDef { Column = "Aktif", Label = "Aktif ürün", Kind = FieldKind.Bool, Default = true }
        },
        Headers = new()
        {
            ["SupplementID"] = "No", ["Ad"] = "Ürün", ["Marka"] = "Marka", ["Kategori"] = "Kategori",
            ["Miktar"] = "Miktar", ["Fiyat"] = "Fiyat", ["Stok"] = "Stok", ["StokDurumu"] = "Durum", ["Aktif"] = "Aktif"
        },
        Weights = new()
        {
            ["SupplementID"] = 6, ["Ad"] = 22, ["Marka"] = 13, ["Kategori"] = 12,
            ["Miktar"] = 9, ["Fiyat"] = 11, ["Stok"] = 8, ["StokDurumu"] = 10, ["Aktif"] = 8
        }
    };

    public static CrudConfig SupplementSatislari() => new()
    {
        Title = "Mağaza Satışları",
        EntityName = "mağaza satışı",
        KeyColumn = "SatisID",
        ListSp = "sp_SupplementSatis_Listele",
        InsertSp = "sp_SupplementSatis_Ekle",
        UpdateSp = "sp_SupplementSatis_Guncelle",
        DeleteSp = "sp_SupplementSatis_Sil",
        NewButtonText = "Yeni Satış",
        DeletePrompt = "Bu mağaza satış kaydını silmek istediğinize emin misiniz?\n\nSatış silinince adet kadar stok ürüne geri eklenir.",
        Fields = new[]
        {
            new FieldDef
            {
                Column = "UyeID", Label = "Üye", Kind = FieldKind.Combo, Required = true,
                ComboSp = "sp_Uye_Kombo", ComboValue = "UyeID", ComboDisplay = "AdSoyad"
            },
            new FieldDef
            {
                Column = "SupplementID", Label = "Ürün", Kind = FieldKind.Combo, Required = true,
                ComboSp = "sp_Supplement_Kombo", ComboValue = "SupplementID", ComboDisplay = "Etiket"
            },
            new FieldDef { Column = "Adet", Label = "Adet", Kind = FieldKind.Number, Min = 1, Max = 100, Increment = 1, Default = 1 }
        },
        Headers = new()
        {
            ["SatisID"] = "No", ["UyeAdSoyad"] = "Üye", ["SupplementAd"] = "Ürün", ["Kategori"] = "Kategori",
            ["Adet"] = "Adet", ["BirimFiyat"] = "Birim Fiyat", ["ToplamTutar"] = "Toplam", ["SatisTarihi"] = "Satış Tarihi"
        },
        HiddenColumns = new() { "UyeID", "SupplementID" },
        Weights = new()
        {
            ["SatisID"] = 6, ["UyeAdSoyad"] = 19, ["SupplementAd"] = 22, ["Kategori"] = 11,
            ["Adet"] = 7, ["BirimFiyat"] = 11, ["ToplamTutar"] = 11, ["SatisTarihi"] = 15
        }
    };
}

// ------------------------------------------------------------------------------
//  CrudPage — ortak ekran: arama, tablo, form, ekle/güncelle/sil
// ------------------------------------------------------------------------------

public sealed class CrudPage : UserControl, IRefreshable
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private static readonly string[] TimeFormats = { @"hh\:mm", @"h\:mm" };

    private readonly CrudConfig _cfg;
    private readonly DataGridView _grid = Ui.Grid();
    private readonly TextBox _search = Ui.Input();
    private readonly Label _lblCount = Ui.Label("", 8.5f, Theme.Muted);
    private readonly Label _lblMode = Ui.Label("Yeni kayıt", 8.5f, Theme.Muted);
    private readonly FlowLayoutPanel _fieldsFlow = new();
    private readonly Button _btnNew;
    private readonly Button _btnSave;
    private readonly Button _btnClear;
    private readonly Button _btnDelete;
    private readonly Dictionary<string, Control> _editors = new();
    private readonly List<(FieldDef Field, Panel Panel)> _fieldPanels = new();
    private readonly System.Windows.Forms.Timer _searchTimer = new() { Interval = 320 };

    private DataTable? _table;
    private bool _combosLoaded;
    private bool _suspend;
    private int? _editingId;

    public CrudPage(CrudConfig cfg)
    {
        _cfg = cfg;
        Dock = DockStyle.Fill;
        BackColor = Theme.Bg;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            BackColor = Theme.Bg, Margin = new Padding(0)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 352));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        
        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Card, ColumnCount = 1, RowCount = 2,
            Margin = new Padding(0, 0, 16, 0), Padding = new Padding(16, 8, 16, 12)
        };
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Card, ColumnCount = 2, RowCount = 1, Margin = new Padding(0)
        };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var leftFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Card, WrapContents = false, Margin = new Padding(0)
        };
        _search.Width = 260;
        _search.PlaceholderText = "Ara: " + cfg.Title;
        _search.Margin = new Padding(0, 6, 12, 0);
        _search.TextChanged += (_, _) =>
        {
            if (_table is null) return;
            _searchTimer.Stop();
            _searchTimer.Start();
        };
        _searchTimer.Tick += (_, _) =>
        {
            _searchTimer.Stop();
            try { Reload(resetEditor: true); }
            catch (Exception ex) { Ui.ShowError(this, ex); }
        };
        _lblCount.Margin = new Padding(0, 14, 0, 0);
        leftFlow.Controls.Add(_search);
        leftFlow.Controls.Add(_lblCount);

        _btnNew = Ui.PrimaryButton("+ " + cfg.NewButtonText, 146);
        _btnNew.Height = 36;
        _btnNew.Margin = new Padding(0, 7, 0, 0);
        _btnNew.Anchor = AnchorStyles.Right;
        _btnNew.Click += (_, _) => StartNew();

        toolbar.Controls.Add(leftFlow, 0, 0);
        toolbar.Controls.Add(_btnNew, 1, 0);

        _grid.SelectionChanged += Grid_SelectionChanged;

        left.Controls.Add(toolbar, 0, 0);
        left.Controls.Add(_grid, 0, 1);

        
        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Card, ColumnCount = 1, RowCount = 3,
            Margin = new Padding(0), Padding = new Padding(16, 12, 16, 14)
        };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));

        var head = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Card, ColumnCount = 2, RowCount = 1, Margin = new Padding(0)
        };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var formTitle = Ui.Label("Kayıt Bilgileri", 11, Theme.Text, FontStyle.Bold);
        formTitle.Anchor = AnchorStyles.Left;
        _lblMode.Anchor = AnchorStyles.Right;
        _lblMode.Margin = new Padding(0, 6, 0, 0);
        head.Controls.Add(formTitle, 0, 0);
        head.Controls.Add(_lblMode, 1, 0);

        _fieldsFlow.Dock = DockStyle.Fill;
        _fieldsFlow.FlowDirection = FlowDirection.TopDown;
        _fieldsFlow.WrapContents = false;
        _fieldsFlow.AutoScroll = true;
        _fieldsFlow.BackColor = Theme.Card;
        _fieldsFlow.Padding = new Padding(0, 6, 0, 4);
        _fieldsFlow.Margin = new Padding(0);
        _fieldsFlow.SizeChanged += (_, _) => ResizeFields();
        BuildFields();

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Card, FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false, Padding = new Padding(0, 14, 0, 0), Margin = new Padding(0)
        };
        _btnSave = Ui.PrimaryButton("Kaydet", 140);
        _btnSave.Margin = new Padding(0, 0, 6, 0);
        _btnSave.Click += (_, _) => Save();
        _btnClear = Ui.GhostButton("Temizle", 92);
        _btnClear.Click += (_, _) => StartNew();
        _btnDelete = Ui.DangerButton("Sil", 92);
        _btnDelete.Enabled = false;
        _btnDelete.Margin = new Padding(6, 0, 0, 0);
        _btnDelete.Click += (_, _) => Delete();
        buttons.Controls.Add(_btnSave);
        buttons.Controls.Add(_btnClear);
        buttons.Controls.Add(_btnDelete);

        right.Controls.Add(head, 0, 0);
        right.Controls.Add(_fieldsFlow, 0, 1);
        right.Controls.Add(buttons, 0, 2);

        root.Controls.Add(left, 0, 0);
        root.Controls.Add(right, 1, 0);
        Controls.Add(root);
    }

    public void RefreshData()
    {
        EnsureCombosLoaded();
        Reload(resetEditor: true);
    }

    private void BuildFields()
    {
        foreach (var f in _cfg.Fields)
        {
            if (f.Kind == FieldKind.Bool)
            {
                var check = new CheckBox
                {
                    Text = f.Label,
                    AutoSize = true,
                    ForeColor = Theme.Text,
                    BackColor = Theme.Card,
                    Font = Theme.F(10),
                    Cursor = Cursors.Hand,
                    Location = new Point(0, 12),
                    UseMnemonic = false
                };
                var checkPanel = new Panel
                {
                    BackColor = Theme.Card, Height = 46, Width = 300, Margin = new Padding(0, 2, 0, 2)
                };
                checkPanel.Controls.Add(check);
                _editors[f.Column] = check;
                _fieldPanels.Add((f, checkPanel));
                _fieldsFlow.Controls.Add(checkPanel);
                continue;
            }

            var panel = new Panel
            {
                BackColor = Theme.Card,
                Height = f.Kind == FieldKind.Multiline ? 100 : 68,
                Width = 300,
                Margin = new Padding(0, 0, 0, 2)
            };
            var label = new Label
            {
                Text = f.Label + (f.Required ? " *" : ""),
                AutoSize = true,
                Font = Theme.F(8.5f, FontStyle.Bold),
                ForeColor = Theme.Muted,
                BackColor = Color.Transparent,
                Location = new Point(0, 2),
                UseMnemonic = false
            };
            var editor = CreateEditor(f);
            editor.Location = new Point(0, 24);
            editor.Width = 300;

            panel.Controls.Add(label);
            panel.Controls.Add(editor);
            _editors[f.Column] = editor;
            _fieldPanels.Add((f, panel));
            _fieldsFlow.Controls.Add(panel);
        }
        ResizeFields();
    }

    private Control CreateEditor(FieldDef f)
    {
        switch (f.Kind)
        {
            case FieldKind.Text:
            case FieldKind.Time:
            case FieldKind.Multiline:
                var textBox = Ui.Input(f.Placeholder, f.Kind == FieldKind.Multiline);
                textBox.Height = f.Kind == FieldKind.Multiline ? 62 : 32;
                return textBox;

            case FieldKind.Number:
            case FieldKind.Money:
                return new NumericUpDown
                {
                    Minimum = f.Min,
                    Maximum = f.Max,
                    DecimalPlaces = f.Kind == FieldKind.Money ? 2 : 0,
                    Increment = f.Increment,
                    ThousandsSeparator = true,
                    BackColor = Theme.Input,
                    ForeColor = Theme.Text,
                    BorderStyle = BorderStyle.FixedSingle,
                    Font = Theme.F(10),
                    AutoSize = false,
                    Height = 32,
                    TextAlign = HorizontalAlignment.Left
                };

            case FieldKind.Date:
                return new DarkDatePicker { Height = 32 };

            case FieldKind.Combo:
                var combo = Ui.Combo();
                if (f.Items is not null)
                    combo.Items.AddRange(f.Items);
                return combo;

            default:
                return Ui.Input(f.Placeholder);
        }
    }

    private void ResizeFields()
    {
        int width = Math.Max(160, _fieldsFlow.ClientSize.Width - 24);
        foreach (var (field, panel) in _fieldPanels)
        {
            if (panel.Width == width) continue;
            panel.Width = width;
            if (field.Kind != FieldKind.Bool && _editors.TryGetValue(field.Column, out var editor))
                editor.Width = width;
        }
    }

    private void EnsureCombosLoaded()
    {
        if (_combosLoaded) return;

        foreach (var f in _cfg.Fields)
        {
            if (f.Kind != FieldKind.Combo || f.ComboSp is null) continue;

            var combo = (ComboBox)_editors[f.Column];
            var table = Db.Query(f.ComboSp);
            string valueMember = f.ComboValue ?? table.Columns[0].ColumnName;
            string displayMember = f.ComboDisplay
                                   ?? (table.Columns.Count > 1 ? table.Columns[1].ColumnName : table.Columns[0].ColumnName);

            combo.DisplayMember = displayMember;
            combo.ValueMember = valueMember;
            combo.DataSource = table;
            combo.SelectedIndex = -1;
        }

        _combosLoaded = true;
    }

    private void Reload(bool resetEditor)
    {
        _suspend = true;
        try
        {
            var search = _search.Text.Trim();
            var raw = search.Length == 0
                ? Db.Query(_cfg.ListSp)
                : Db.Query(_cfg.ListSp, Db.P(_cfg.SearchParameter, search));

            var table = Ui.NormalizeForDisplay(raw);
            _table = table;
            _grid.DataSource = table;

            foreach (var hidden in _cfg.HiddenColumns)
                if (table.Columns.Contains(hidden))
                    _grid.Columns[hidden]!.Visible = false;

            Ui.ApplyHeaders(_grid, _cfg.Headers);
            Ui.ApplyFormats(_grid);
            Ui.SetWeights(_grid, _cfg.Weights);
            _lblCount.Text = $"{table.Rows.Count} kayıt";

            if (resetEditor) ClearEditorCore();
        }
        finally
        {
            _suspend = false;
        }
    }

    private void ClearEditorCore()
    {
        _editingId = null;
        foreach (var f in _cfg.Fields)
            SetEditorValue(f, DefaultValue(f));
        _btnSave.Text = "Kaydet";
        _btnDelete.Enabled = false;
        SetMode("Yeni kayıt", Theme.Muted);
    }

    private static object? DefaultValue(FieldDef f)
    {
        return f.Kind switch
        {
            FieldKind.Bool => f.Default is bool b ? b : true,
            FieldKind.Date => f.DefaultToday ? DateTime.Today : f.Default is DateTime d ? d : null,
            FieldKind.Combo => f.Default,
            FieldKind.Time => f.Default as string ?? "18:30",
            FieldKind.Number or FieldKind.Money => f.Default ?? f.Min,
            _ => f.Default?.ToString()
        };
    }

    private void SetEditorValue(FieldDef f, object? value)
    {
        var editor = _editors[f.Column];
        switch (f.Kind)
        {
            case FieldKind.Text:
            case FieldKind.Multiline:
                editor.Text = value?.ToString() ?? string.Empty;
                break;

            case FieldKind.Time:
                editor.Text = value is TimeSpan ts ? ts.ToString(@"hh\:mm") : value?.ToString() ?? string.Empty;
                break;

            case FieldKind.Number:
            case FieldKind.Money:
                var numeric = (NumericUpDown)editor;
                decimal number = 0;
                if (value is not null)
                {
                    try { number = Convert.ToDecimal(value, CultureInfo.InvariantCulture); }
                    catch { number = 0; }
                }
                numeric.Value = Math.Clamp(number, numeric.Minimum, numeric.Maximum);
                break;

            case FieldKind.Date:
                var picker = (DarkDatePicker)editor;
                DateTime? date = value switch
                {
                    DateTime dt => dt,
                    string s when DateTime.TryParse(s, Tr, DateTimeStyles.None, out var parsed) => parsed,
                    _ => null
                };
                picker.Value = date;
                break;

            case FieldKind.Bool:
                ((CheckBox)editor).Checked = value switch
                {
                    bool flag => flag,
                    string text => text.Equals("Evet", StringComparison.OrdinalIgnoreCase),
                    _ => false
                };
                break;

            case FieldKind.Combo:
                var combo = (ComboBox)editor;
                if (f.ComboSp is not null)
                {
                    if (value is null)
                    {
                        combo.SelectedIndex = combo.Items.Count > 0 ? 0 : -1;
                    }
                    else
                    {
                        try { combo.SelectedValue = Convert.ToInt32(value, CultureInfo.InvariantCulture); }
                        catch { combo.SelectedIndex = -1; }
                    }
                }
                else
                {
                    var text = value?.ToString();
                    if (text is null)
                        combo.SelectedIndex = combo.Items.Count > 0 ? 0 : -1;
                    else
                        combo.SelectedItem = combo.Items.Contains(text) ? text : null;
                }
                break;
        }
    }

    private void Grid_SelectionChanged(object? sender, EventArgs e)
    {
        if (_suspend) return;
        if (_grid.CurrentRow?.DataBoundItem is not DataRowView view) return;
        LoadRow(view.Row);
    }

    
    private void LoadRow(DataRow row)
    {
        _suspend = true;
        try
        {
            _editingId = Convert.ToInt32(row[_cfg.KeyColumn], CultureInfo.InvariantCulture);
            foreach (var f in _cfg.Fields)
            {
                object? value = row.Table.Columns.Contains(f.Column) && row[f.Column] != DBNull.Value
                    ? row[f.Column]
                    : null;
                SetEditorValue(f, value);
            }
            _btnSave.Text = "Güncelle";
            _btnDelete.Enabled = true;
            SetMode($"Düzenleme · #{_editingId}", Theme.Accent);
        }
        finally
        {
            _suspend = false;
        }
    }

    private void StartNew()
    {
        _suspend = true;
        try
        {
            _grid.ClearSelection();
            ClearEditorCore();
        }
        finally
        {
            _suspend = false;
        }

        var first = _cfg.Fields.FirstOrDefault(f => f.Kind != FieldKind.Bool);
        if (first is not null) _editors[first.Column].Focus();
    }

    private bool TryReadField(FieldDef f, out object? value, out string? error)
    {
        error = null;
        value = null;
        var editor = _editors[f.Column];

        switch (f.Kind)
        {
            case FieldKind.Text:
            case FieldKind.Multiline:
                var text = editor.Text.Trim();
                if (f.Required && text.Length == 0)
                {
                    error = $"{f.Label} alanı zorunludur.";
                    return false;
                }
                value = text.Length == 0 ? null : text;
                return true;

            case FieldKind.Time:
                var timeText = editor.Text.Trim();
                if (timeText.Length == 0)
                {
                    error = $"{f.Label} alanı zorunludur (SS:DD).";
                    return false;
                }
                if (!TimeSpan.TryParseExact(timeText, TimeFormats, CultureInfo.InvariantCulture, out var time) &&
                    !TimeSpan.TryParse(timeText, CultureInfo.InvariantCulture, out time))
                {
                    error = $"{f.Label} biçimi SS:DD olmalıdır (örn. 18:30).";
                    return false;
                }
                if (time < TimeSpan.Zero || time >= TimeSpan.FromDays(1))
                {
                    error = $"{f.Label} 00:00 ile 23:59 arasında olmalıdır.";
                    return false;
                }
                value = time;
                return true;

            case FieldKind.Number:
                value = (int)((NumericUpDown)editor).Value;
                return true;

            case FieldKind.Money:
                value = ((NumericUpDown)editor).Value;
                return true;

            case FieldKind.Date:
                var picker = (DarkDatePicker)editor;
                if (!picker.HasText)
                {
                    if (f.Required)
                    {
                        error = $"{f.Label} alanı zorunludur (gg.aa.yyyy).";
                        return false;
                    }
                    value = null;
                    return true;
                }
                var date = picker.Value;
                if (date is null)
                {
                    error = $"{f.Label} geçerli bir tarih olmalıdır (gg.aa.yyyy).";
                    return false;
                }
                value = date.Value;
                return true;

            case FieldKind.Bool:
                value = ((CheckBox)editor).Checked;
                return true;

            case FieldKind.Combo:
                var combo = (ComboBox)editor;
                if (combo.SelectedIndex < 0)
                {
                    error = $"{f.Label} seçilmelidir.";
                    return false;
                }
                if (f.ComboSp is not null)
                {
                    var selected = combo.SelectedValue;
                    if (selected is null || selected == DBNull.Value)
                    {
                        error = $"{f.Label} seçilmelidir.";
                        return false;
                    }
                    value = selected;
                    return true;
                }
                value = combo.SelectedItem?.ToString();
                if (value is null && f.Required)
                {
                    error = $"{f.Label} seçilmelidir.";
                    return false;
                }
                return true;

            default:
                return true;
        }
    }

    private void Save()
    {
        var parameters = new List<SqlParameter>();
        foreach (var f in _cfg.Fields)
        {
            if (!TryReadField(f, out var value, out var error))
            {
                MessageBox.Show(this, error, "Eksik veya Hatalı Bilgi",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                _editors[f.Column].Focus();
                return;
            }
            parameters.Add(Db.P("@" + f.Column, value));
        }

        try
        {
            bool isUpdate = _editingId.HasValue;
            if (isUpdate)
            {
                parameters.Add(Db.P("@" + _cfg.KeyColumn, _editingId!.Value));
                Db.Exec(_cfg.UpdateSp, parameters.ToArray());
            }
            else
            {
                Db.Exec(_cfg.InsertSp, parameters.ToArray());
            }

            Reload(resetEditor: true);
            SetMode(isUpdate ? "Kayıt güncellendi ✓" : "Kayıt eklendi ✓", Theme.Green);
        }
        catch (Exception ex)
        {
            Ui.ShowError(this, ex);
        }
    }

    private void Delete()
    {
        if (_editingId is not int id) return;

        var prompt = _cfg.DeletePrompt ?? $"Bu {_cfg.EntityName} kaydını silmek istediğinize emin misiniz?";
        var answer = MessageBox.Show(this, prompt, "Silme Onayı",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;

        try
        {
            Db.Exec(_cfg.DeleteSp, Db.P("@" + _cfg.KeyColumn, id));
            Reload(resetEditor: true);

            if (_cfg.SoftDeleteColumn is not null && RowExists(id))
            {
                SetMode("Pasife alındı", Theme.Amber);
                MessageBox.Show(this, _cfg.SoftDeleteMessage ?? "Kayıt pasife alındı.", "Bilgi",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                SetMode("Kayıt silindi ✓", Theme.Green);
            }
        }
        catch (Exception ex)
        {
            Ui.ShowError(this, ex);
        }
    }

    private bool RowExists(int id)
    {
        if (_table is null || !_table.Columns.Contains(_cfg.KeyColumn)) return false;
        foreach (DataRow row in _table.Rows)
            if (Convert.ToInt32(row[_cfg.KeyColumn], CultureInfo.InvariantCulture) == id)
                return true;
        return false;
    }

    private void SetMode(string text, Color color)
    {
        _lblMode.Text = text;
        _lblMode.ForeColor = color;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _searchTimer.Dispose();
        base.Dispose(disposing);
    }
}

// ##############################################################################
//  9) GENEL BAKIŞ SAYFASI
// ##############################################################################

public sealed class DashboardPage : UserControl, IRefreshable
{
    private static readonly CultureInfo Tr = new("tr-TR");

    private readonly StatCard _cardUye = new("Toplam Üye", Theme.Accent);
    private readonly StatCard _cardAktif = new("Aktif Üyelik", Theme.Green);
    private readonly StatCard _cardGelir = new("Bu Ay Gelir", Theme.Blue);
    private readonly StatCard _cardYaklasan = new("Yaklaşan Bitiş", Theme.Amber);
    private readonly StatCard _cardMagaza = new("Mağaza Geliri", Theme.Purple);

    private readonly RevenueChart _chart = new() { Dock = DockStyle.Fill };
    private readonly Label _lblChartTotal = Ui.Label("", 9.5f, Theme.Accent, FontStyle.Bold);
    private readonly DataGridView _gridExpiring = Ui.Grid();
    private readonly DataGridView _gridRecent = Ui.Grid();

    public DashboardPage()
    {
        Dock = DockStyle.Fill;
        BackColor = Theme.Bg;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3,
            BackColor = Theme.Bg, Margin = new Padding(0)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 290));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        
        var stats = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1,
            BackColor = Theme.Bg, Margin = new Padding(0)
        };
        for (int i = 0; i < 5; i++) stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _cardMagaza.Margin = new Padding(0);
        stats.Controls.Add(_cardUye, 0, 0);
        stats.Controls.Add(_cardAktif, 1, 0);
        stats.Controls.Add(_cardGelir, 2, 0);
        stats.Controls.Add(_cardYaklasan, 3, 0);
        stats.Controls.Add(_cardMagaza, 4, 0);
        root.Controls.Add(stats, 0, 0);

        
        var middle = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            BackColor = Theme.Bg, Margin = new Padding(0, 12, 0, 0)
        };
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        middle.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var chartCard = BuildChartCard();
        chartCard.Margin = new Padding(0, 0, 16, 0);
        var expiringCard = BuildExpiringCard();
        middle.Controls.Add(chartCard, 0, 0);
        middle.Controls.Add(expiringCard, 1, 0);
        root.Controls.Add(middle, 0, 1);

        
        var recentCard = BuildRecentCard();
        recentCard.Margin = new Padding(0, 12, 0, 0);
        root.Controls.Add(recentCard, 0, 2);

        Controls.Add(root);
    }

    private Control BuildChartCard()
    {
        var card = Ui.Card(16);
        card.Padding = new Padding(18, 10, 18, 8);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            BackColor = Theme.Card, Margin = new Padding(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var head = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            BackColor = Theme.Card, Margin = new Padding(0)
        };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var title = Ui.Label("Aylık Gelir Trendi", 11, Theme.Text, FontStyle.Bold);
        title.Anchor = AnchorStyles.Left;
        _lblChartTotal.Anchor = AnchorStyles.Right;
        _lblChartTotal.Margin = new Padding(0, 5, 0, 0);
        head.Controls.Add(title, 0, 0);
        head.Controls.Add(_lblChartTotal, 1, 0);

        layout.Controls.Add(head, 0, 0);
        layout.Controls.Add(_chart, 0, 1);
        card.Controls.Add(layout);
        return card;
    }

    private Control BuildExpiringCard()
    {
        var card = Ui.Card(16);
        card.Padding = new Padding(16, 10, 16, 8);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            BackColor = Theme.Card, Margin = new Padding(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var head = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            BackColor = Theme.Card, Margin = new Padding(0)
        };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var title = Ui.Label("Bitişi Yaklaşan Üyelikler", 11, Theme.Text, FontStyle.Bold);
        title.Anchor = AnchorStyles.Left;
        var hint = Ui.Label("15 gün", 8.5f, Theme.Accent, FontStyle.Bold);
        hint.Anchor = AnchorStyles.Right;
        hint.Margin = new Padding(0, 5, 0, 0);
        head.Controls.Add(title, 0, 0);
        head.Controls.Add(hint, 1, 0);

        _gridExpiring.RowTemplate.Height = 36;
        _gridExpiring.ColumnHeadersHeight = 38;
        _gridExpiring.DefaultCellStyle.Font = Theme.F(9);
        _gridExpiring.ColumnHeadersDefaultCellStyle.Font = Theme.F(8f, FontStyle.Bold);

        layout.Controls.Add(head, 0, 0);
        layout.Controls.Add(_gridExpiring, 0, 1);
        card.Controls.Add(layout);
        return card;
    }

    private Control BuildRecentCard()
    {
        var card = Ui.Card(16);
        card.Padding = new Padding(16, 10, 16, 8);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            BackColor = Theme.Card, Margin = new Padding(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var head = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            BackColor = Theme.Card, Margin = new Padding(0)
        };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var title = Ui.Label("Son Ödemeler", 11, Theme.Text, FontStyle.Bold);
        title.Anchor = AnchorStyles.Left;
        var hint = Ui.Label("En güncel 8 işlem", 8.5f, Theme.Muted);
        hint.Anchor = AnchorStyles.Right;
        hint.Margin = new Padding(0, 5, 0, 0);
        head.Controls.Add(title, 0, 0);
        head.Controls.Add(hint, 1, 0);

        _gridRecent.RowTemplate.Height = 36;
        _gridRecent.ColumnHeadersHeight = 36;

        layout.Controls.Add(head, 0, 0);
        layout.Controls.Add(_gridRecent, 0, 1);
        card.Controls.Add(layout);
        return card;
    }

    public void RefreshData()
    {
        
        var summary = Db.Query("sp_Istatistik_Ozet");
        if (summary.Rows.Count > 0)
        {
            var r = summary.Rows[0];
            _cardUye.SetValue(Convert.ToInt32(r["ToplamUye"]).ToString("N0", Tr), "Aktif üye kaydı");
            _cardAktif.SetValue(Convert.ToInt32(r["AktifUyelik"]).ToString("N0", Tr),
                $"{r["AktifDers"]} aktif ders · {r["AktifEgitmen"]} eğitmen");
            _cardGelir.SetValue(Convert.ToDecimal(r["AylikGelir"]).ToString("N0", Tr) + " ₺",
                "Bu ay tahsil edilen");
            _cardYaklasan.SetValue(Convert.ToInt32(r["YaklasanBitis"]).ToString("N0", Tr),
                "Önümüzdeki 15 gün");
        }

        
        var store = Db.Query("sp_Magaza_Ozet");
        if (store.Rows.Count > 0)
        {
            var s = store.Rows[0];
            _cardMagaza.SetValue(Convert.ToDecimal(s["BuAyGelir"]).ToString("N0", Tr) + " ₺",
                $"{s["BuAySatis"]} satış · {s["AktifUrun"]} ürün");
        }

        
        var revenue = Db.Query("sp_Rapor_AylikGelir");
        var points = new List<(string Label, decimal Value)>();
        foreach (DataRow row in revenue.Rows)
        {
            int year = Convert.ToInt32(row["Yil"]);
            int month = Convert.ToInt32(row["Ay"]);
            if (month is < 1 or > 12) continue;
            string label = new DateTime(year, month, 1).ToString("MMM", Tr);
            points.Add((label, Convert.ToDecimal(row["ToplamGelir"])));
        }
        var lastSix = points.Skip(Math.Max(0, points.Count - 6)).ToList();
        _chart.SetData(lastSix);
        _lblChartTotal.Text = lastSix.Count == 0
            ? string.Empty
            : "Son 6 ay toplamı · " + lastSix.Sum(p => p.Value).ToString("N0", Tr) + " ₺";

        
        var expiring = Db.Query("sp_Rapor_SuresiYaklasanlar", Db.P("@Gun", 15));
        _gridExpiring.DataSource = expiring;
        HideColumns(_gridExpiring, "UyelikID", "Telefon");
        Ui.ApplyHeaders(_gridExpiring, new Dictionary<string, string>
        {
            ["UyeAdSoyad"] = "Üye", ["PlanAdi"] = "Plan", ["BitisTarihi"] = "Bitiş", ["KalanGun"] = "Kalan"
        });
        Ui.ApplyFormats(_gridExpiring);
        Ui.SetWeights(_gridExpiring, ("UyeAdSoyad", 40), ("PlanAdi", 24), ("BitisTarihi", 22), ("KalanGun", 14));

        
        var recent = Db.Query("sp_SonOdemeler", Db.P("@Top", 8));
        _gridRecent.DataSource = recent;
        HideColumns(_gridRecent, "OdemeID");
        Ui.ApplyHeaders(_gridRecent, new Dictionary<string, string>
        {
            ["Uye"] = "Üye", ["PlanAdi"] = "Plan", ["Tutar"] = "Tutar", ["OdemeTarihi"] = "Tarih", ["OdemeYontemi"] = "Yöntem"
        });
        Ui.ApplyFormats(_gridRecent);
        Ui.SetWeights(_gridRecent, ("Uye", 32), ("PlanAdi", 20), ("Tutar", 16), ("OdemeTarihi", 16), ("OdemeYontemi", 16));
    }

    private static void HideColumns(DataGridView grid, params string[] names)
    {
        foreach (var name in names)
            if (grid.Columns.Contains(name))
                grid.Columns[name]!.Visible = false;
    }
}

// ##############################################################################
//  10) MAĞAZA VİTRİNİ SAYFASI (hızlı satış)
// ##############################################################################

/// <summary>
/// Mağaza vitrini: supplement ürün kartları (kategori rengi + stok durumu), kategori/arama filtresi,
/// hızlı satış paneli (üye + adet → sp_SupplementSatis_Ekle) ve son mağaza satışları.
/// Satış yapılınca stok veritabanındaki trigger ile otomatik düşer; kurallar (stok, pasif ürün) SQL'dedir.
/// </summary>
public sealed class StorePage : UserControl, IRefreshable
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private static readonly string[] Categories =
    {
        "Tüm Kategoriler", "Protein", "Kreatin", "Amino Asit", "Vitamin", "Pre-Workout", "Yağ Yakıcı", "Enerji Barı"
    };

    private sealed class Product
    {
        public int Id;
        public string Name = "";
        public string Brand = "";
        public string Category = "";
        public int Amount;
        public decimal Price;
        public int Stock;
        public bool Active;
        public string StockText = "";
        public Color StockColor;
    }

    private sealed class ProductCard
    {
        public required Panel Root { get; init; }
        public required Panel Stripe { get; init; }
        public required Label Price { get; init; }
        public required Label SelectedTag { get; init; }
        public required Product Product { get; init; }
    }

    private readonly FlowLayoutPanel _cards = new();
    private readonly TextBox _search = Ui.Input("Ürün, marka veya kategori ara...");
    private readonly ComboBox _category = Ui.Combo();
    private readonly Label _lblCount = Ui.Label("", 8.5f, Theme.Muted);
    private readonly Label _lblEmpty = Ui.Label("Aramanıza uygun ürün bulunamadı.", 10.5f, Theme.Muted);
    private readonly List<Product> _products = new();
    private readonly List<ProductCard> _productCards = new();
    private readonly System.Windows.Forms.Timer _searchTimer = new() { Interval = 320 };

    private readonly Label _lblSelName = Ui.Label("Ürün seçin", 12.5f, Theme.Text, FontStyle.Bold);
    private readonly Label _lblSelMeta = Ui.Label("Soldaki vitrinden bir ürüne tıkla.", 8.5f, Theme.Muted);
    private readonly Label _lblSelPrice = Ui.Label("—", 19, Theme.Accent, FontStyle.Bold);
    private readonly Label _lblSelStock = Ui.Label("", 9, Theme.Muted, FontStyle.Bold);
    private readonly ComboBox _cmbMember = Ui.Combo();
    private readonly NumericUpDown _numQty = new();
    private readonly Label _lblTotal = Ui.Label("Toplam: —", 14, Theme.Text, FontStyle.Bold);
    private readonly Button _btnSell = Ui.PrimaryButton("SATIŞI TAMAMLA", 336);
    private readonly Label _lblStatus = Ui.Label("", 9, Theme.Muted);
    private readonly Label _lblMonth = Ui.Label("", 9, Theme.Muted);
    private readonly DataGridView _gridRecent = Ui.Grid();

    private Product? _selected;
    private bool _loading;

    public StorePage()
    {
        Dock = DockStyle.Fill;
        BackColor = Theme.Bg;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            BackColor = Theme.Bg, Margin = new Padding(0)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 372));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(BuildLeft(), 0, 0);
        root.Controls.Add(BuildRight(), 1, 0);
        Controls.Add(root);

        _searchTimer.Tick += (_, _) =>
        {
            _searchTimer.Stop();
            try { ReloadData(_selected?.Id ?? 0); }
            catch (Exception ex) { Ui.ShowError(this, ex); }
        };
    }

    private Control BuildLeft()
    {
        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Bg, ColumnCount = 1, RowCount = 3,
            Margin = new Padding(0, 0, 16, 0), Padding = new Padding(0)
        };
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 274));

        
        var toolbar = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Margin = new Padding(0) };
        var lblSearch = Ui.Label("ARA", 8, Theme.Muted, FontStyle.Bold);
        lblSearch.Location = new Point(0, 15);
        _search.Width = 214;
        _search.Location = new Point(36, 6);
        _search.PlaceholderText = "Ürün, marka veya kategori ara...";

        _search.TextChanged += (_, _) =>
        {
            if (_loading) return;
            _searchTimer.Stop();
            _searchTimer.Start();
        };
        _category.Location = new Point(258, 8);
        _category.Width = 180;
        _category.Items.AddRange(Categories);
        _category.SelectedIndex = 0;
        _category.SelectedIndexChanged += (_, _) =>
        {
            if (_loading) return;
            try { ReloadData(_selected?.Id ?? 0); }
            catch (Exception ex) { Ui.ShowError(this, ex); }
        };
        _lblCount.Location = new Point(450, 15);
        toolbar.Controls.Add(lblSearch);
        toolbar.Controls.Add(_search);
        toolbar.Controls.Add(_category);
        toolbar.Controls.Add(_lblCount);
        left.Controls.Add(toolbar, 0, 0);

        
        _cards.Dock = DockStyle.Fill;
        _cards.BackColor = Theme.Bg;
        _cards.AutoScroll = true;
        _cards.WrapContents = true;
        _cards.FlowDirection = FlowDirection.LeftToRight;
        _cards.Padding = new Padding(0, 4, 2, 4);
        _cards.Margin = new Padding(0);
        _lblEmpty.BackColor = Theme.Bg;
        _lblEmpty.Margin = new Padding(4, 24, 0, 0);
        _lblEmpty.Visible = false;
        _cards.Controls.Add(_lblEmpty);
        left.Controls.Add(_cards, 0, 1);

        
        var recentHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(0, 12, 0, 0), Margin = new Padding(0) };
        var recentCard = Ui.Card(12);
        recentCard.Dock = DockStyle.Fill;
        var recentLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Card, ColumnCount = 1, RowCount = 2, Margin = new Padding(0)
        };
        recentLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        recentLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        recentLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var head = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Card, ColumnCount = 2, RowCount = 1, Margin = new Padding(0)
        };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var title = Ui.Label("Son Mağaza Satışları", 10.5f, Theme.Text, FontStyle.Bold);
        title.Anchor = AnchorStyles.Left;
        var hint = Ui.Label("En güncel 8 işlem · stok otomatik düşer, silinince geri eklenir", 8.5f, Theme.Muted);
        hint.Anchor = AnchorStyles.Right;
        hint.Margin = new Padding(0, 6, 0, 0);
        head.Controls.Add(title, 0, 0);
        head.Controls.Add(hint, 1, 0);

        _gridRecent.RowTemplate.Height = 30;
        _gridRecent.ColumnHeadersHeight = 32;
        _gridRecent.DefaultCellStyle.Font = Theme.F(9);
        _gridRecent.ColumnHeadersDefaultCellStyle.Font = Theme.F(8, FontStyle.Bold);
        recentLayout.Controls.Add(head, 0, 0);
        recentLayout.Controls.Add(_gridRecent, 0, 1);
        recentCard.Controls.Add(recentLayout);
        recentHost.Controls.Add(recentCard);
        left.Controls.Add(recentHost, 0, 2);
        return left;
    }

    private Control BuildRight()
    {
        var card = Ui.Card(18);
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Margin = new Padding(0) };

        var title = Ui.Label("Hızlı Satış", 13, Theme.Text, FontStyle.Bold);
        title.Location = new Point(0, 0);
        var sub = new Label
        {
            Text = "Ürün seç, üyeyi ve adedi belirle.",
            AutoSize = false, Size = new Size(336, 34), Location = new Point(0, 30),
            Font = Theme.F(8.5f), ForeColor = Theme.Muted, BackColor = Color.Transparent
        };

        var selPanel = new Panel { Location = new Point(0, 66), Size = new Size(336, 128), BackColor = Theme.CardAlt };
        _lblSelName.AutoSize = false;
        _lblSelName.AutoEllipsis = true;
        _lblSelName.Location = new Point(12, 10);
        _lblSelName.Size = new Size(312, 24);
        _lblSelName.BackColor = Color.Transparent;
        _lblSelMeta.AutoSize = false;
        _lblSelMeta.AutoEllipsis = true;
        _lblSelMeta.Location = new Point(12, 36);
        _lblSelMeta.Size = new Size(312, 18);
        _lblSelMeta.BackColor = Color.Transparent;
        _lblSelPrice.AutoSize = false;
        _lblSelPrice.Location = new Point(12, 58);
        _lblSelPrice.Size = new Size(200, 38);
        _lblSelPrice.BackColor = Color.Transparent;
        _lblSelPrice.Font = Theme.Display(20, FontStyle.Bold);
        _lblSelStock.AutoSize = false;
        _lblSelStock.Location = new Point(196, 72);
        _lblSelStock.Size = new Size(128, 20);
        _lblSelStock.TextAlign = ContentAlignment.MiddleRight;
        _lblSelStock.BackColor = Color.Transparent;
        selPanel.Controls.Add(_lblSelName);
        selPanel.Controls.Add(_lblSelMeta);
        selPanel.Controls.Add(_lblSelPrice);
        selPanel.Controls.Add(_lblSelStock);

        var lblMember = Ui.Label("ÜYE", 8, Theme.Muted, FontStyle.Bold);
        lblMember.Location = new Point(0, 208);
        _cmbMember.Location = new Point(0, 226);
        _cmbMember.Width = 336;

        var lblQty = Ui.Label("ADET", 8, Theme.Muted, FontStyle.Bold);
        lblQty.Location = new Point(0, 272);
        _numQty.Minimum = 1;
        _numQty.Maximum = 100;
        _numQty.Value = 1;
        _numQty.DecimalPlaces = 0;
        _numQty.Increment = 1;
        _numQty.BackColor = Theme.Input;
        _numQty.ForeColor = Theme.Text;
        _numQty.BorderStyle = BorderStyle.FixedSingle;
        _numQty.Font = Theme.F(11, FontStyle.Bold);
        _numQty.AutoSize = false;
        _numQty.TextAlign = HorizontalAlignment.Center;
        _numQty.Location = new Point(0, 290);
        _numQty.Size = new Size(110, 34);
        _numQty.ValueChanged += (_, _) => UpdateTotal();
        var qtyHint = Ui.Label("1 – 100 adet · stok SQL'de", 8.5f, Theme.Muted);
        qtyHint.Location = new Point(122, 299);

        _lblTotal.Location = new Point(0, 342);
        _lblTotal.AutoSize = false;
        _lblTotal.Size = new Size(336, 30);

        _btnSell.Location = new Point(0, 380);
        _btnSell.Size = new Size(336, 46);
        _btnSell.Font = Theme.F(11, FontStyle.Bold);
        _btnSell.Click += (_, _) => Sell();

        _lblStatus.AutoSize = false;
        _lblStatus.Location = new Point(0, 436);
        _lblStatus.Size = new Size(336, 46);

        var sep = new Panel { Location = new Point(0, 494), Size = new Size(336, 1), BackColor = Theme.Border };
        var monthTitle = Ui.Label("MAĞAZA ÖZETİ (BU AY)", 8, Theme.Muted, FontStyle.Bold);
        monthTitle.Location = new Point(0, 504);
        _lblMonth.AutoSize = false;
        _lblMonth.Location = new Point(0, 522);
        _lblMonth.Size = new Size(336, 44);
        _lblMonth.Text = "";

        body.Controls.Add(title);
        body.Controls.Add(sub);
        body.Controls.Add(selPanel);
        body.Controls.Add(lblMember);
        body.Controls.Add(_cmbMember);
        body.Controls.Add(lblQty);
        body.Controls.Add(_numQty);
        body.Controls.Add(qtyHint);
        body.Controls.Add(_lblTotal);
        body.Controls.Add(_btnSell);
        body.Controls.Add(_lblStatus);
        body.Controls.Add(monthTitle);
        body.Controls.Add(sep);
        body.Controls.Add(_lblMonth);
        card.Controls.Add(body);
        return card;
    }

    public void RefreshData()
    {
        LoadMembers();
        ReloadData(_selected?.Id ?? 0);
    }

    private void LoadMembers()
    {
        object? keep = _cmbMember.SelectedValue;
        var table = Db.Query("sp_Uye_Kombo");
        _cmbMember.DisplayMember = "AdSoyad";
        _cmbMember.ValueMember = "UyeID";
        _cmbMember.DataSource = table;
        _cmbMember.SelectedIndex = -1;
        if (keep is not null && keep != DBNull.Value)
        {
            try
            {
                int id = Convert.ToInt32(keep, CultureInfo.InvariantCulture);
                _cmbMember.SelectedValue = id;
            }
            catch
            {
                
            }
        }
        if (_cmbMember.SelectedIndex < 0 && table.Rows.Count > 0)
            _cmbMember.SelectedIndex = 0;
    }

    private void ReloadData(int keepSelectionId)
    {
        _loading = true;
        try
        {
            string search = _search.Text.Trim();
            var table = search.Length == 0
                ? Db.Query("sp_Supplement_Listele")
                : Db.Query("sp_Supplement_Listele", Db.P("@Arama", search));

            _products.Clear();
            int categoryIndex = _category.SelectedIndex;
            string categoryFilter = categoryIndex > 0 && categoryIndex < Categories.Length ? Categories[categoryIndex] : "";

            foreach (DataRow row in table.Rows)
            {
                var p = new Product
                {
                    Id = Convert.ToInt32(row["SupplementID"], CultureInfo.InvariantCulture),
                    Name = row["Ad"]?.ToString() ?? "",
                    Brand = row["Marka"]?.ToString() ?? "",
                    Category = row["Kategori"]?.ToString() ?? "",
                    Amount = Convert.ToInt32(row["Miktar"], CultureInfo.InvariantCulture),
                    Price = Convert.ToDecimal(row["Fiyat"], CultureInfo.InvariantCulture),
                    Stock = Convert.ToInt32(row["Stok"], CultureInfo.InvariantCulture),
                    Active = Convert.ToBoolean(row["Aktif"], CultureInfo.InvariantCulture)
                };
                (p.StockText, p.StockColor) = StockInfo(p);
                if (categoryFilter.Length > 0 && p.Category != categoryFilter) continue;
                _products.Add(p);
            }

            BuildCards(keepSelectionId);
            _lblCount.Text = $"{_products.Count} ürün";

            
            var recent = Db.Query("sp_SupplementSatis_Listele");
            var top = recent.Clone();
            int n = 0;
            foreach (DataRow r in recent.Rows)
            {
                if (n++ >= 8) break;
                top.ImportRow(r);
            }
            _gridRecent.DataSource = top;
            foreach (var hidden in new[] { "SatisID", "UyeID", "SupplementID", "Kategori", "BirimFiyat" })
                if (top.Columns.Contains(hidden))
                    _gridRecent.Columns[hidden]!.Visible = false;
            Ui.ApplyHeaders(_gridRecent, new Dictionary<string, string>
            {
                ["SatisTarihi"] = "Tarih", ["UyeAdSoyad"] = "Üye", ["SupplementAd"] = "Ürün", ["Adet"] = "Adet", ["ToplamTutar"] = "Toplam"
            });
            Ui.ApplyFormats(_gridRecent);
            Ui.SetWeights(_gridRecent, ("SatisTarihi", 25f), ("UyeAdSoyad", 19f), ("SupplementAd", 31f), ("Adet", 7f), ("ToplamTutar", 16f));
            if (_gridRecent.Columns.Contains("SatisTarihi"))
                _gridRecent.Columns["SatisTarihi"]!.DisplayIndex = 0;

            
            var ozet = Db.Query("sp_Magaza_Ozet");
            if (ozet.Rows.Count > 0)
            {
                var r = ozet.Rows[0];
                _lblMonth.Text =
                    $"Bu ay mağaza geliri: {Convert.ToDecimal(r["BuAyGelir"], CultureInfo.InvariantCulture).ToString("N2", Tr)} ₺ ({r["BuAySatis"]} satış)\n" +
                    $"{r["AktifUrun"]} aktif ürün · {r["ToplamStok"]} adet stok · {r["KritikStok"]} kritik stok (≤ 5)";
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private void BuildCards(int keepSelectionId)
    {
        _cards.SuspendLayout();
        foreach (var c in _productCards)
        {
            _cards.Controls.Remove(c.Root);
            c.Root.Dispose();
        }
        _productCards.Clear();

        foreach (var p in _products)
        {
            var catColor = CategoryColor(p.Category);
            var root = new Panel
            {
                Size = new Size(236, 148),
                Margin = new Padding(0, 0, 8, 8),
                BackColor = Theme.CardAlt,
                Cursor = Cursors.Hand
            };
            var stripe = new Panel { Location = new Point(0, 0), Size = new Size(4, 148), BackColor = catColor };

            var badge = new Label
            {
                Text = p.Category.ToUpper(Tr), AutoSize = true, Location = new Point(14, 10),
                Font = Theme.F(7.5f, FontStyle.Bold), ForeColor = catColor, BackColor = Color.Transparent,
                UseMnemonic = false, Cursor = Cursors.Hand
            };
            var stock = new Label
            {
                Text = p.StockText, AutoSize = false, Location = new Point(140, 10), Size = new Size(86, 18),
                TextAlign = ContentAlignment.MiddleRight, Font = Theme.F(8, FontStyle.Bold),
                ForeColor = p.StockColor, BackColor = Color.Transparent, UseMnemonic = false, Cursor = Cursors.Hand
            };
            var name = new Label
            {
                Text = p.Name, AutoSize = false, AutoEllipsis = false, Location = new Point(14, 30), Size = new Size(214, 38),
                Font = Theme.F(10f, FontStyle.Bold), ForeColor = Theme.Text, BackColor = Color.Transparent,
                UseMnemonic = false, Cursor = Cursors.Hand
            };
            var brand = new Label
            {
                Text = $"{p.Brand} · {p.Amount.ToString("N0", Tr)} g/ml", AutoSize = false, AutoEllipsis = true,
                Location = new Point(14, 70), Size = new Size(214, 18),
                Font = Theme.F(8.5f), ForeColor = Theme.Muted, BackColor = Color.Transparent,
                UseMnemonic = false, Cursor = Cursors.Hand
            };
            var price = new Label
            {
                Text = p.Price.ToString("N2", Tr) + " ₺", AutoSize = false, Location = new Point(14, 98), Size = new Size(214, 30),
                Font = Theme.Display(15, FontStyle.Bold), ForeColor = Theme.Accent, BackColor = Color.Transparent,
                UseMnemonic = false, Cursor = Cursors.Hand
            };
            var selTag = new Label
            {
                Text = "SEÇİLİ", AutoSize = false, Location = new Point(160, 124), Size = new Size(68, 16),
                TextAlign = ContentAlignment.MiddleRight, Font = Theme.F(7.5f, FontStyle.Bold),
                ForeColor = Theme.Accent, BackColor = Color.Transparent, UseMnemonic = false,
                Cursor = Cursors.Hand, Visible = false
            };

            var card = new ProductCard { Root = root, Stripe = stripe, Price = price, SelectedTag = selTag, Product = p };
            var clickTargets = new Control[] { root, stripe, badge, stock, name, brand, price, selTag };
            foreach (var target in clickTargets)
                target.Click += (_, _) => SelectProduct(p);

            root.Controls.Add(selTag);
            root.Controls.Add(price);
            root.Controls.Add(brand);
            root.Controls.Add(name);
            root.Controls.Add(stock);
            root.Controls.Add(badge);
            root.Controls.Add(stripe);
            _cards.Controls.Add(root);
            _productCards.Add(card);
        }

        _lblEmpty.Visible = _products.Count == 0;
        if (_products.Count == 0)
        {
            _cards.Controls.SetChildIndex(_lblEmpty, 0);
        }
        _cards.ResumeLayout(true);

        Product? sel = keepSelectionId > 0 ? _products.FirstOrDefault(x => x.Id == keepSelectionId) : null;
        if (sel is null)
            sel = _products.FirstOrDefault(p => p.Active && p.Stock > 0) ?? _products.FirstOrDefault();
        SelectProduct(sel);
    }

    private void SelectProduct(Product? p)
    {
        _selected = p;
        foreach (var c in _productCards)
        {
            bool isSel = p is not null && c.Product.Id == p.Id;
            c.Root.BackColor = isSel ? Theme.AccentDim : Theme.CardAlt;
            c.Stripe.BackColor = isSel ? Theme.Accent : CategoryColor(c.Product.Category);
            c.SelectedTag.Visible = isSel;
            c.Price.ForeColor = isSel ? Theme.AccentHover : Theme.Accent;
        }

        if (p is null)
        {
            _lblSelName.Text = "Ürün seçin";
            _lblSelMeta.Text = "Soldaki vitrinden bir ürüne tıkla.";
            _lblSelPrice.Text = "—";
            _lblSelStock.Text = "";
        }
        else
        {
            _lblSelName.Text = p.Name;
            _lblSelMeta.Text = $"{p.Brand} · {p.Category} · {p.Amount.ToString("N0", Tr)} g/ml";
            _lblSelPrice.Text = p.Price.ToString("N2", Tr) + " ₺";
            _lblSelStock.Text = p.StockText;
            _lblSelStock.ForeColor = p.StockColor;
        }
        UpdateTotal();
    }

    private void UpdateTotal()
    {
        bool canSell = _selected is not null && _selected.Active && _selected.Stock > 0;
        _btnSell.Enabled = canSell;
        if (_selected is null)
        {
            _lblTotal.Text = "Toplam: —";
            return;
        }
        int qty = (int)_numQty.Value;
        decimal total = _selected.Price * qty;
        _lblTotal.Text = $"Toplam: {total.ToString("N2", Tr)} ₺  ({qty} adet)";
        _lblTotal.ForeColor = canSell ? Theme.Text : Theme.Muted;
    }

    private void Sell()
    {
        if (_selected is null)
        {
            SetStatus("Önce vitrinden bir ürün seç.", Theme.Amber);
            return;
        }
        if (_cmbMember.SelectedValue is null || _cmbMember.SelectedValue == DBNull.Value)
        {
            SetStatus("Satış için listeden bir üye seç.", Theme.Amber);
            return;
        }
        if (!_selected.Active)
        {
            SetStatus("Pasif ürün satılamaz. Ürünler sayfasından aktifleştirin.", Theme.Amber);
            return;
        }
        int memberId = Convert.ToInt32(_cmbMember.SelectedValue, CultureInfo.InvariantCulture);
        int qty = (int)_numQty.Value;
        string productName = _selected.Name;
        decimal unit = _selected.Price;
        try
        {
            Db.Exec("sp_SupplementSatis_Ekle",
                Db.P("@UyeID", memberId), Db.P("@SupplementID", _selected.Id), Db.P("@Adet", qty));
            ReloadData(_selected.Id);
            SetStatus($"Satış tamamlandı ✓  {qty} × {productName} = {(unit * qty).ToString("N2", Tr)} ₺  ·  stok güncellendi.", Theme.Green);
            _numQty.Value = 1;
        }
        catch (Exception ex)
        {
            Ui.ShowError(this, ex);
            SetStatus("Satış yapılamadı: " + Ui.FriendlyError(ex), Theme.Red);
        }
    }

    private void SetStatus(string text, Color color)
    {
        _lblStatus.Text = text;
        _lblStatus.ForeColor = color;
    }

    private static (string Text, Color Color) StockInfo(Product p)
    {
        if (!p.Active) return ("Pasif", Theme.Muted);
        if (p.Stock <= 0) return ("Tükendi", Theme.Red);
        if (p.Stock <= 5) return ($"Kritik: {p.Stock}", Theme.Amber);
        return ($"Stok: {p.Stock}", Theme.Green);
    }

    private static Color CategoryColor(string category) => category switch
    {
        "Protein" => Theme.Blue,
        "Kreatin" => Theme.Purple,
        "Amino Asit" => Theme.Green,
        "Vitamin" => Theme.Amber,
        "Pre-Workout" => Theme.Red,
        "Yağ Yakıcı" => Color.FromArgb(251, 146, 60),
        "Enerji Barı" => Color.FromArgb(244, 114, 182),
        _ => Theme.Muted
    };
}

// ##############################################################################
//  11) RAPORLAR SAYFASI (9 rapor)
// ##############################################################################

public sealed class ReportsPage : UserControl, IRefreshable
{
    private sealed class ReportDef
    {
        public required string Title { get; init; }
        public required string Description { get; init; }
        public required string Sp { get; init; }
        public SqlParameter[] Params { get; init; } = Array.Empty<SqlParameter>();
        public Dictionary<string, string> Headers { get; init; } = new();
        public string[] Hidden { get; init; } = Array.Empty<string>();
        public (string Column, float Weight)[] Weights { get; init; } = Array.Empty<(string, float)>();
    }

    private static readonly ReportDef[] Reports =
    {
        new()
        {
            Title = "Aylık Gelir",
            Description = "Son 12 ayın ödeme adedi ve toplam geliri (vw_AylikGelir).",
            Sp = "sp_Rapor_AylikGelir",
            Headers = new() { ["Yil"] = "Yıl", ["Ay"] = "Ay", ["OdemeSayisi"] = "Ödeme Sayısı", ["ToplamGelir"] = "Toplam Gelir" },
            Weights = new[] { ("Yil", 16f), ("Ay", 12f), ("OdemeSayisi", 28f), ("ToplamGelir", 44f) }
        },
        new()
        {
            Title = "En Çok Ödeyen Üyeler",
            Description = "Toplam ödemeye göre ilk 5 üye (vw_EnCokOdeyenUyeler).",
            Sp = "sp_Rapor_EnCokOdeyenUyeler",
            Params = new[] { Db.P("@Top", 5) },
            Headers = new() { ["UyeAdSoyad"] = "Üye", ["Telefon"] = "Telefon", ["OdemeSayisi"] = "Ödeme Sayısı", ["ToplamOdeme"] = "Toplam Ödeme" },
            Hidden = new[] { "UyeID" },
            Weights = new[] { ("UyeAdSoyad", 36f), ("Telefon", 24f), ("OdemeSayisi", 18f), ("ToplamOdeme", 22f) }
        },
        new()
        {
            Title = "En Pahalı Plan",
            Description = "Fiyatı en yüksek üyelik planı ve abone sayısı (vw_EnPahaliPlan).",
            Sp = "sp_Rapor_EnPahaliPlan",
            Headers = new() { ["PlanID"] = "No", ["PlanAdi"] = "Plan", ["SureAy"] = "Süre (Ay)", ["Fiyat"] = "Fiyat", ["UyeSayisi"] = "Abone Sayısı" },
            Weights = new[] { ("PlanID", 10f), ("PlanAdi", 30f), ("SureAy", 18f), ("Fiyat", 20f), ("UyeSayisi", 22f) }
        },
        new()
        {
            Title = "Popüler Dersler",
            Description = "Ders kayıt sayısı ve kapasite doluluk oranları (vw_PopulerDersler).",
            Sp = "sp_Rapor_PopulerDersler",
            Headers = new()
            {
                ["DersAdi"] = "Ders", ["Egitmen"] = "Eğitmen", ["Gun"] = "Gün", ["BaslangicSaati"] = "Saat",
                ["Kapasite"] = "Kapasite", ["Kayitli"] = "Kayıtlı", ["DolulukYuzde"] = "Doluluk %"
            },
            Hidden = new[] { "DersID" },
            Weights = new[] { ("DersAdi", 26f), ("Egitmen", 20f), ("Gun", 14f), ("BaslangicSaati", 10f), ("Kapasite", 10f), ("Kayitli", 10f), ("DolulukYuzde", 10f) }
        },
        new()
        {
            Title = "Süresi Yaklaşan Üyelikler",
            Description = "Önümüzdeki 15 gün içinde bitecek aktif üyelikler (vw_SuresiYaklasanUyelikler).",
            Sp = "sp_Rapor_SuresiYaklasanlar",
            Params = new[] { Db.P("@Gun", 15) },
            Headers = new() { ["UyeAdSoyad"] = "Üye", ["Telefon"] = "Telefon", ["PlanAdi"] = "Plan", ["BitisTarihi"] = "Bitiş", ["KalanGun"] = "Kalan Gün" },
            Hidden = new[] { "UyelikID" },
            Weights = new[] { ("UyeAdSoyad", 32f), ("Telefon", 22f), ("PlanAdi", 20f), ("BitisTarihi", 16f), ("KalanGun", 10f) }
        },
        new()
        {
            Title = "Eğitmen Ders Yükü",
            Description = "Eğitmen başına ders sayısı ve toplam kayıt (vw_EgitmenDersYuku).",
            Sp = "sp_Rapor_EgitmenYuku",
            Headers = new() { ["EgitmenAdSoyad"] = "Eğitmen", ["Uzmanlik"] = "Uzmanlık", ["DersSayisi"] = "Ders Sayısı", ["ToplamKayit"] = "Toplam Kayıt" },
            Hidden = new[] { "EgitmenID" },
            Weights = new[] { ("EgitmenAdSoyad", 30f), ("Uzmanlik", 32f), ("DersSayisi", 18f), ("ToplamKayit", 20f) }
        },
        new()
        {
            Title = "Üye Detay",
            Description = "Üyelerin plan, üyelik ve toplam ödeme özeti (vw_UyeDetay).",
            Sp = "sp_Rapor_UyeDetay",
            Headers = new()
            {
                ["AdSoyad"] = "Üye", ["Telefon"] = "Telefon", ["Email"] = "E-posta", ["PlanAdi"] = "Plan",
                ["BaslangicTarihi"] = "Başlangıç", ["BitisTarihi"] = "Bitiş", ["Durum"] = "Durum", ["ToplamOdeme"] = "Toplam Ödeme"
            },
            Hidden = new[] { "UyeID" },
            Weights = new[] { ("AdSoyad", 20f), ("Telefon", 15f), ("Email", 20f), ("PlanAdi", 12f), ("BaslangicTarihi", 13f), ("BitisTarihi", 13f), ("Durum", 12f), ("ToplamOdeme", 14f) }
        },
        new()
        {
            Title = "Denetim Kayıtları",
            Description = "Trigger'ların üye, ödeme, ders ve mağaza işlemleri için yazdığı log kayıtları.",
            Sp = "sp_Denetim_Listele",
            Headers = new()
            {
                ["TabloAdi"] = "Tablo", ["Islem"] = "İşlem", ["KayitID"] = "Kayıt No", ["Aciklama"] = "Açıklama",
                ["Kullanici"] = "Kullanıcı", ["Tarih"] = "Tarih"
            },
            Hidden = new[] { "DenetimID" },
            Weights = new[] { ("TabloAdi", 10f), ("Islem", 11f), ("KayitID", 8f), ("Aciklama", 42f), ("Kullanici", 18f), ("Tarih", 16f) }
        },
        new()
        {
            Title = "Mağaza Satış Özeti",
            Description = "Son 12 ayın mağaza (supplement) satış adedi ve toplam geliri (vw_MagazaSatisOzet).",
            Sp = "sp_Rapor_MagazaSatisOzet",
            Headers = new() { ["Yil"] = "Yıl", ["Ay"] = "Ay", ["SatisSayisi"] = "Satış Sayısı", ["ToplamGelir"] = "Toplam Gelir" },
            Weights = new[] { ("Yil", 16f), ("Ay", 12f), ("SatisSayisi", 28f), ("ToplamGelir", 44f) }
        },
        new()
        {
            Title = "En Çok Satan Supplementler",
            Description = "Ürün başına satılan adet, toplam gelir ve kalan stok (vw_EnCokSatanSupplementler).",
            Sp = "sp_Rapor_EnCokSatanSupplementler",
            Params = new[] { Db.P("@Top", 10) },
            Headers = new()
            {
                ["Urun"] = "Ürün", ["Kategori"] = "Kategori", ["SatisSayisi"] = "Satış Sayısı", ["SatilanAdet"] = "Satılan Adet",
                ["ToplamGelir"] = "Toplam Gelir", ["Stok"] = "Kalan Stok"
            },
            Hidden = new[] { "SupplementID" },
            Weights = new[] { ("Urun", 34f), ("Kategori", 14f), ("SatisSayisi", 12f), ("SatilanAdet", 12f), ("ToplamGelir", 14f), ("Stok", 12f) }
        }
    };

    private readonly DataGridView _grid = Ui.Grid();
    private readonly Label _lblReportTitle = Ui.Label("", 13, Theme.Text, FontStyle.Bold);
    private readonly Label _lblReportDesc = Ui.Label("", 8.5f, Theme.Muted);
    private readonly Label _lblCount = Ui.Label("", 8.5f, Theme.Muted);
    private readonly Label _lblSp = Ui.Label("", 8.5f, Theme.Muted);
    private readonly List<Button> _buttons = new();
    private readonly ToolTip _toolTip = new();
    private int _selected = -1;

    public ReportsPage()
    {
        Dock = DockStyle.Fill;
        BackColor = Theme.Bg;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            BackColor = Theme.Bg, Margin = new Padding(0)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        
        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Card, ColumnCount = 1, RowCount = 3,
            Padding = new Padding(14, 14, 14, 12), Margin = new Padding(0, 0, 16, 0)
        };
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var leftTitle = Ui.Label("Raporlar", 12, Theme.Text, FontStyle.Bold);
        leftTitle.Dock = DockStyle.Fill;
        var leftHint = Ui.Label("Özel sorgular · view sonuçları · denetim", 8.5f, Theme.Muted);
        leftHint.Dock = DockStyle.Top;
        left.Controls.Add(leftTitle, 0, 0);
        left.Controls.Add(leftHint, 0, 1);

        var list = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Card, ColumnCount = 1,
            RowCount = Reports.Length + 1, AutoScroll = true, Margin = new Padding(0, 6, 0, 0)
        };
        list.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < Reports.Length; i++)
        {
            list.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            int index = i;
            var def = Reports[i];
            var button = new Button
            {
                Text = def.Title,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 4),
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Card,
                ForeColor = Theme.Text,
                Font = Theme.F(9.5f),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(14, 0, 6, 0),
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
                UseMnemonic = false
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Theme.CardAlt;
            button.FlatAppearance.MouseDownBackColor = Theme.CardAlt;
            button.Click += (_, _) => ShowReport(index);
            _toolTip.SetToolTip(button, def.Description);
            _buttons.Add(button);
            list.Controls.Add(button, 0, i);
        }
        list.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.Controls.Add(list, 0, 2);

        
        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Card, ColumnCount = 1, RowCount = 3,
            Padding = new Padding(16, 12, 16, 10), Margin = new Padding(0)
        };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

        var head = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Card, ColumnCount = 2, RowCount = 2, Margin = new Padding(0)
        };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        head.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblReportTitle.Dock = DockStyle.Fill;
        _lblReportDesc.Dock = DockStyle.Fill;
        _lblCount.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        _lblCount.Margin = new Padding(0, 0, 0, 2);
        head.Controls.Add(_lblReportTitle, 0, 0);
        head.Controls.Add(_lblCount, 1, 0);
        head.SetColumnSpan(_lblReportDesc, 2);
        head.Controls.Add(_lblReportDesc, 0, 1);

        _lblSp.Dock = DockStyle.Fill;
        _lblSp.Font = new Font("Consolas", 8.5f);
        _lblSp.TextAlign = ContentAlignment.MiddleLeft;

        right.Controls.Add(head, 0, 0);
        right.Controls.Add(_grid, 0, 1);
        right.Controls.Add(_lblSp, 0, 2);

        root.Controls.Add(left, 0, 0);
        root.Controls.Add(right, 1, 0);
        Controls.Add(root);
    }

    public void RefreshData()
    {
        ShowReport(_selected >= 0 ? _selected : 0);
    }

    public void ShowReport(int index)
    {
        if (index < 0 || index >= Reports.Length) return;
        _selected = index;
        var def = Reports[index];

        for (int i = 0; i < _buttons.Count; i++)
        {
            bool active = i == index;
            var b = _buttons[i];
            b.BackColor = active ? Theme.AccentDim : Theme.Card;
            b.ForeColor = active ? Theme.Accent : Theme.Muted;
            b.Font = Theme.F(9.5f, active ? FontStyle.Bold : FontStyle.Regular);
        }

        _lblReportTitle.Text = def.Title;
        _lblReportDesc.Text = def.Description;
        _lblSp.Text = "Kaynak: " + def.Sp + (def.Params.Length > 0 ? "  (" + string.Join(", ", def.Params.Select(p => $"{p.ParameterName} = {p.Value}")) + ")" : string.Empty);

        try
        {
            // Rapor tanımları statik tutulduğu için parametreler her çağrıda yeniden üretilmeli
            // (aynı SqlParameter nesnesi ikinci bir komuta eklenemez).
            var freshParams = def.Params.Select(p => Db.P(p.ParameterName, p.Value)).ToArray();
            var table = Db.Query(def.Sp, freshParams);
            _grid.DataSource = table;

            foreach (var hidden in def.Hidden)
                if (table.Columns.Contains(hidden))
                    _grid.Columns[hidden]!.Visible = false;

            Ui.ApplyHeaders(_grid, def.Headers);
            Ui.ApplyFormats(_grid);
            Ui.SetWeights(_grid, def.Weights);

            _lblCount.Text = $"{table.Rows.Count} satır";
        }
        catch (Exception ex)
        {
            _lblCount.Text = "Hata";
            Ui.ShowError(this, ex);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _toolTip.Dispose();
        base.Dispose(disposing);
    }
}

// ##############################################################################
//  12) BAĞLANTI AYARLARI PENCERESİ
// ##############################################################################

public sealed class SettingsDialog : Form
{
    private readonly TextBox _txtConnection;
    private readonly Label _lblStatus;

    public AppSettings Settings { get; }

    public SettingsDialog(AppSettings current)
    {
        Settings = new AppSettings { ConnectionString = current.ConnectionString };

        Text = "Bağlantı Ayarları";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(680, 306);
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.F(9.5f);
        AutoScaleMode = AutoScaleMode.Dpi;

        var title = Ui.Label("SQL Server Bağlantısı", 14, Theme.Text, FontStyle.Bold);
        title.Location = new Point(24, 20);

        var desc = new Label
        {
            Text = "FIT yalnızca stored procedure çağırır. Sunucu adını ve veritabanını bağlantı dizesinde belirtin.",
            AutoSize = false,
            Size = new Size(632, 34),
            Location = new Point(24, 52),
            Font = Theme.F(9),
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent
        };

        var lbl = Ui.Label("BAĞLANTI DİZESİ", 8.5f, Theme.Muted, FontStyle.Bold);
        lbl.Location = new Point(24, 94);

        _txtConnection = Ui.Input("Server=localhost;Database=FitDB;...");
        _txtConnection.Location = new Point(24, 118);
        _txtConnection.Width = 632;
        _txtConnection.Text = Settings.ConnectionString;

        var hint = new Label
        {
            Text = "Örnek:  Server=localhost;Database=FitDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=False;\nSQLEXPRESS için:  Server=.\\SQLEXPRESS;Database=FitDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=False;",
            AutoSize = false,
            Size = new Size(632, 40),
            Location = new Point(24, 158),
            Font = Theme.F(8),
            ForeColor = Theme.Amber,
            BackColor = Color.Transparent
        };

        _lblStatus = Ui.Label("", 8.5f, Theme.Muted);
        _lblStatus.AutoSize = false;
        _lblStatus.Size = new Size(632, 22);
        _lblStatus.Location = new Point(24, 204);

        var btnTest = Ui.GhostButton("Bağlantıyı Test Et", 168);
        btnTest.Location = new Point(24, 246);
        btnTest.Click += (_, _) => TestConnection();

        var btnInstall = Ui.GhostButton("Veritabanını Kur", 164);
        btnInstall.Location = new Point(200, 246);
        btnInstall.Visible = DbSetup.HasScript;
        btnInstall.Click += (_, _) => InstallDatabase(btnInstall);

        var btnCancel = Ui.GhostButton("İptal", 100);
        btnCancel.Location = new Point(400, 246);
        btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        var btnSave = Ui.PrimaryButton("Kaydet", 132);
        btnSave.Location = new Point(510, 246);
        btnSave.Click += (_, _) => SaveAndClose();

        Controls.Add(title);
        Controls.Add(desc);
        Controls.Add(lbl);
        Controls.Add(_txtConnection);
        Controls.Add(hint);
        Controls.Add(_lblStatus);
        Controls.Add(btnTest);
        Controls.Add(btnInstall);
        Controls.Add(btnCancel);
        Controls.Add(btnSave);

        CancelButton = btnCancel;
        Shown += (_, _) => { _txtConnection.Focus(); _txtConnection.SelectAll(); };
    }

    private void TestConnection()
    {
        var candidate = _txtConnection.Text.Trim();
        if (candidate.Length == 0)
        {
            SetStatus("Bağlantı dizesi boş olamaz.", Theme.Red);
            return;
        }

        var previous = Db.ConnectionString;
        try
        {
            Db.ConnectionString = candidate;
            var result = Db.Query("sp_Saglik_Kontrol");
            if (result.Rows.Count > 0)
            {
                var db = result.Rows[0]["Veritabani"]?.ToString();
                var user = result.Rows[0]["Kullanici"]?.ToString();
                SetStatus($"Bağlantı başarılı ✓  Veritabanı: {db}  ·  Kullanıcı: {user}", Theme.Green);
            }
            else
            {
                SetStatus("Bağlantı kuruldu ancak yanıt alınamadı.", Theme.Amber);
            }
        }
        catch (Exception ex)
        {
            SetStatus("Bağlantı kurulamadı: " + Ui.FriendlyError(ex), Theme.Red);
        }
        finally
        {
            Db.ConnectionString = previous;
        }
    }

    private void InstallDatabase(Control invoker)
    {
        var candidate = _txtConnection.Text.Trim();
        if (candidate.Length == 0)
        {
            SetStatus("Bağlantı dizesi boş olamaz.", Theme.Red);
            return;
        }

        invoker.Enabled = false;
        Cursor = Cursors.WaitCursor;
        try
        {
            DbSetup.Install(candidate, null);
            Cursor = Cursors.Default;
            invoker.Enabled = true;
            SetStatus("FitDB kuruldu ✓  Artık Kaydet'e basıp uygulamayı kullanabilirsiniz.", Theme.Green);
        }
        catch (Exception ex)
        {
            Cursor = Cursors.Default;
            invoker.Enabled = true;
            SetStatus("Kurulamadı: " + Ui.FriendlyError(ex), Theme.Red);
        }
    }

    private void SaveAndClose()
    {
        var value = _txtConnection.Text.Trim();
        if (value.Length == 0)
        {
            SetStatus("Bağlantı dizesi boş olamaz.", Theme.Red);
            return;
        }
        Settings.ConnectionString = value;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void SetStatus(string text, Color color)
    {
        _lblStatus.Text = text;
        _lblStatus.ForeColor = color;
    }
}

// ##############################################################################
//  13) ANA PENCERE (menü, sayfa geçişleri, hata ekranı)
// ##############################################################################

public sealed class MainForm : Form
{
    public sealed record PageMeta(string Title, string Subtitle);

    public static readonly (string Key, string Menu, PageMeta Meta)[] NavItems =
    {
        ("dashboard", "Genel Bakış",     new("Genel Bakış",          "FIT performans özeti ve güncel hareketler")),
        ("uyeler",     "Üyeler",         new("Üyeler",              "Üye kayıtlarını yönetin, arayın ve güncelleyin")),
        ("planlar",    "Üyelik Planları",new("Üyelik Planları",     "Paketleri, süreleri ve fiyatları yönetin")),
        ("egitmenler", "Eğitmenler",     new("Eğitmenler",          "Eğitmen kadrosu ve maaş bilgileri")),
        ("dersler",    "Dersler",        new("Dersler",             "Haftalık ders programı, kapasite ve doluluk")),
        ("uyelikler",  "Üyelikler",      new("Üyelikler",           "Üye–plan eşleşmeleri ve geçerlilik süreleri")),
        ("odemeler",   "Ödemeler",       new("Ödemeler",            "Tahsilat kayıtları ve ödeme yöntemleri")),
        ("kayitlar",   "Ders Kayıtları", new("Ders Kayıtları",      "Üyelerin derslere kaydı (kapasite kontrollü)")),
        ("magaza",     "Mağaza",         new("Mağaza",              "Supplement vitrini, stok durumu ve hızlı satış")),
        ("urunler",    "Mağaza Ürünleri", new("Mağaza Ürünleri",    "Supplement ürünleri, fiyatlar ve stok yönetimi")),
        ("satislar",   "Mağaza Satışları", new("Mağaza Satışları",  "Satış kayıtları; düzenleme ve silme (stok otomatik güncellenir)")),
        ("raporlar",   "Raporlar",       new("Raporlar",            "Özel sorgular, view sonuçları, mağaza raporları ve denetim kayıtları"))
    };

    private AppSettings _settings;
    private readonly Dictionary<string, Control> _pages = new();
    private readonly Dictionary<string, NavButton> _navButtons = new();
    private readonly Panel _content;
    private readonly Label _lblTitle;
    private readonly Label _lblSubtitle;
    private readonly Label _lblDate;
    private Label _lblConn = null!;
    private string _current = "dashboard";

    public string CurrentPage => _current;

    public MainForm(AppSettings settings)
    {
        _settings = settings;
        AppSettings.Current = settings;
        Db.ConnectionString = settings.ConnectionString;

        Text = "FIT — Spor Salonu Yönetim Sistemi";
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.F(9.5f);
        ClientSize = new Size(1440, 900);
        MinimumSize = new Size(1200, 760);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        KeyPreview = true;
        DoubleBuffered = true;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = Theme.Bg,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 244));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var sidebar = BuildSidebar();
        root.Controls.Add(sidebar, 0, 0);
        root.SetRowSpan(sidebar, 2);

        var header = BuildHeader(out _lblTitle, out _lblSubtitle, out _lblDate);
        root.Controls.Add(header, 1, 0);

        _content = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            Padding = new Padding(22, 16, 22, 18),
            Margin = new Padding(0)
        };
        root.Controls.Add(_content, 1, 1);

        Controls.Add(root);

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F5 && _current is not null)
            {
                ReloadAll();
                e.Handled = true;
            }
        };

        // Pencere ilk açıldığında Genel Bakış sayfasını yükle (aksi hâlde içerik boş kalır).
        Shown += (_, _) => ShowPage(_current);
    }

    private Control BuildSidebar()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Sidebar,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));

        
        var logo = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18, 22, 12, 12), BackColor = Theme.Sidebar };
        var mark = new Panel { Location = new Point(18, 20), Size = new Size(40, 40), BackColor = Theme.Accent };
        mark.Controls.Add(new Label
        {
            Text = "F",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.Display(19, FontStyle.Bold),
            ForeColor = Color.FromArgb(10, 14, 10),
            BackColor = Color.Transparent
        });
        var brand = new FlowLayoutPanel
        {
            Location = new Point(68, 17),
            Size = new Size(170, 30),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.Sidebar,
            Margin = new Padding(0)
        };
        brand.Controls.Add(new Label
        {
            Text = "FIT", AutoSize = true, Font = Theme.Display(22, FontStyle.Bold),
            ForeColor = Theme.Accent, BackColor = Color.Transparent, Margin = new Padding(0)
        });
        var tagline = new Label
        {
            Text = "SPOR SALONU YÖNETİMİ",
            AutoSize = true,
            Location = new Point(69, 47),
            Font = Theme.F(7.5f, FontStyle.Bold),
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent
        };
        logo.Controls.Add(mark);
        logo.Controls.Add(brand);
        logo.Controls.Add(tagline);
        panel.Controls.Add(logo, 0, 0);

        
        var navHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Sidebar, AutoScroll = true, Padding = new Padding(0, 8, 0, 8) };
        var nav = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = Theme.Sidebar,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        int row = 0;
        foreach (var item in NavItems)
        {
            nav.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            var btn = new NavButton(item.Menu);
            string key = item.Key;
            btn.Click += (_, _) => ShowPage(key);
            _navButtons[key] = btn;
            nav.Controls.Add(btn, 0, row++);
        }
        nav.RowCount = row;
        navHost.Controls.Add(nav);
        panel.Controls.Add(navHost, 0, 1);

        
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Sidebar,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(18, 8, 18, 14),
            Margin = new Padding(0)
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 10));
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

        var status = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Sidebar, Margin = new Padding(0), WrapContents = false };
        var dot = new Panel { Size = new Size(8, 8), BackColor = Theme.Green, Margin = new Padding(0, 6, 8, 0) };
        _lblConn = new Label
        {
            Text = "SQL Server bağlı",
            AutoSize = true,
            Font = Theme.F(8.5f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        status.Controls.Add(dot);
        status.Controls.Add(_lblConn);
        footer.Controls.Add(status, 0, 0);

        footer.Controls.Add(new Label
        {
            Text = "FIT v1.2  ·  VTYS Dönem Projesi",
            AutoSize = true,
            Font = Theme.F(8),
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        }, 0, 1);

        var settingsBtn = Ui.GhostButton("Bağlantı Ayarları", 206);
        settingsBtn.Height = 34;
        settingsBtn.Dock = DockStyle.Fill;
        settingsBtn.Click += (_, _) => OpenSettings();
        footer.Controls.Add(settingsBtn, 0, 3);

        panel.Controls.Add(footer, 0, 2);
        return panel;
    }

    private Control BuildHeader(out Label title, out Label subtitle, out Label date)
    {
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(24, 0, 22, 0),
            Margin = new Padding(0)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 10, 0, 8)
        };
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        title = new Label
        {
            Text = "Genel Bakış",
            AutoSize = true,
            Font = Theme.Display(20, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 0)
        };
        subtitle = new Label
        {
            Text = "",
            AutoSize = true,
            Font = Theme.F(9.5f),
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent,
            Margin = new Padding(1, 0, 0, 0)
        };
        left.Controls.Add(title, 0, 0);
        left.Controls.Add(subtitle, 0, 1);
        header.Controls.Add(left, 0, 0);

        var right = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            BackColor = Theme.Bg,
            Margin = new Padding(0)
        };

        var refresh = Ui.GhostButton("Yenile  ⟳", 104);
        refresh.Height = 36;
        refresh.Margin = new Padding(0, 23, 0, 0);
        refresh.Click += (_, _) => ReloadAll();

        var dateWrap = new Panel { Size = new Size(200, 84), BackColor = Theme.Bg, Margin = new Padding(0, 0, 14, 0) };
        var dateLabel = new Label
        {
            Text = FormatToday(),
            AutoSize = true,
            Font = Theme.F(9.5f),
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent,
            Location = new Point(0, 32)
        };
        date = dateLabel;
        dateWrap.Controls.Add(dateLabel);
        dateWrap.Resize += (_, _) => dateLabel.Left = dateWrap.Width - dateLabel.Width;

        right.Controls.Add(refresh);
        right.Controls.Add(dateWrap);
        header.Controls.Add(right, 1, 0);

        return header;
    }

    private static string FormatToday()
    {
        var tr = new CultureInfo("tr-TR");
        var now = DateTime.Now;
        var text = now.ToString("dd MMMM yyyy, dddd", tr);
        return char.ToUpper(text[0], tr) + text[1..];
    }

    private UserControl CreatePage(string key) => key switch
    {
        "dashboard" => new DashboardPage(),
        "uyeler"    => new CrudPage(CrudConfigs.Uyeler()),
        "planlar"   => new CrudPage(CrudConfigs.Planlar()),
        "egitmenler"=> new CrudPage(CrudConfigs.Egitmenler()),
        "dersler"   => new CrudPage(CrudConfigs.Dersler()),
        "uyelikler" => new CrudPage(CrudConfigs.Uyelikler()),
        "odemeler"  => new CrudPage(CrudConfigs.Odemeler()),
        "kayitlar"  => new CrudPage(CrudConfigs.Kayitlar()),
        "magaza"    => new StorePage(),
        "urunler"   => new CrudPage(CrudConfigs.Supplementler()),
        "satislar"  => new CrudPage(CrudConfigs.SupplementSatislari()),
        "raporlar"  => new ReportsPage(),
        _ => throw new ArgumentException("Bilinmeyen sayfa: " + key)
    };

    private Panel BuildErrorPanel(string key, Exception ex)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        var card = Ui.Card(28);
        card.Dock = DockStyle.Top;
        card.Height = 264;

        var title = Ui.Label("Veritabanına bağlanılamadı", 15, Theme.Red, FontStyle.Bold);
        title.Location = new Point(4, 6);
        var msg = Ui.Label(Ui.FriendlyError(ex), 10, Theme.Muted);
        msg.MaximumSize = new Size(820, 0);
        msg.Location = new Point(4, 46);
        var hint = Ui.Label(
            "Veritabanı henüz kurulmadıysa \"Veritabanını Kur\" düğmesine basın; FitDB ve örnek veriler otomatik oluşturulur.\n" +
            "Bağlantı dizesini kontrol etmek için: Server=localhost;Database=FitDB;Integrated Security=True;",
            8.5f, Theme.Muted);
        hint.Location = new Point(4, 110);
        var retry = Ui.PrimaryButton("Tekrar Dene", 140);
        retry.Location = new Point(4, 178);
        retry.Click += (_, _) => ReloadAll();
        var set = Ui.GhostButton("Bağlantı Ayarları", 160);
        set.Location = new Point(154, 178);
        set.Click += (_, _) => OpenSettings();
        var install = Ui.GhostButton("Veritabanını Kur", 180);
        install.Location = new Point(324, 178);
        install.Visible = DbSetup.HasScript;
        install.Click += (_, _) => InstallDatabase(install);

        card.Controls.Add(title);
        card.Controls.Add(msg);
        card.Controls.Add(hint);
        card.Controls.Add(retry);
        card.Controls.Add(set);
        card.Controls.Add(install);
        panel.Controls.Add(card);
        return panel;
    }

    public void ShowPage(string key)
    {
        var meta = NavItems.First(n => n.Key == key);
        _lblTitle.Text = meta.Meta.Title;
        _lblSubtitle.Text = meta.Meta.Subtitle;
        _current = key;

        foreach (var (k, btn) in _navButtons)
            btn.Active = k == key;

        if (!_pages.TryGetValue(key, out var page))
            page = CreateAndLoad(key);
        else if (page is IRefreshable refreshable)
        {
            try { refreshable.RefreshData(); }
            catch (Exception ex)
            {
                ReplacePage(key, page, ex);
                page = _pages[key];
            }
        }

        foreach (Control c in _content.Controls)
            c.Visible = ReferenceEquals(c, page);

        if (page.Parent is null)
            _content.Controls.Add(page);
        page.Visible = true;
        page.BringToFront();
    }

    private Control CreateAndLoad(string key)
    {
        try
        {
            var page = CreatePage(key);
            page.Dock = DockStyle.Fill;
            if (page is IRefreshable refreshable)
                refreshable.RefreshData();
            _content.Controls.Add(page);
            _pages[key] = page;
            return page;
        }
        catch (Exception ex)
        {
            var errorPage = BuildErrorPanel(key, ex);
            errorPage.Dock = DockStyle.Fill;
            _content.Controls.Add(errorPage);
            _pages[key] = errorPage;
            return errorPage;
        }
    }

    private void ReplacePage(string key, Control oldPage, Exception ex)
    {
        _content.Controls.Remove(oldPage);
        _pages.Remove(key);
        oldPage.Dispose();
        var errorPage = CreateAndLoad(key);
        errorPage.Visible = true;
    }

    
    public void ReloadAll()
    {
        var keys = _pages.Keys.ToList();
        foreach (var key in keys)
        {
            var page = _pages[key];
            _pages.Remove(key);
            _content.Controls.Remove(page);
            page.Dispose();
        }
        ShowPage(_current);
    }

    private void OpenSettings()
    {
        using var dialog = new SettingsDialog(_settings);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        _settings = dialog.Settings;
        AppSettings.Current = _settings;
        Db.ConnectionString = _settings.ConnectionString;
        try { _settings.Save(); } catch {  }

        var keys = _pages.Keys.ToList();
        foreach (var key in keys)
        {
            var page = _pages[key];
            _pages.Remove(key);
            _content.Controls.Remove(page);
            page.Dispose();
        }
        ShowPage(_current);
    }

    /// <summary>Exe'nin içine gömülü tek dosya SQL betiğiyle FitDB'yi kurar (veya günceller).</summary>
    private void InstallDatabase(Control? invoker = null)
    {
        try
        {
            if (invoker is not null) invoker.Enabled = false;
            Cursor = Cursors.WaitCursor;
            DbSetup.Install(_settings.ConnectionString, null);
            Cursor = Cursors.Default;
            if (invoker is not null) invoker.Enabled = true;
            MessageBox.Show(this,
                "FitDB veritabanı kuruldu. Örnek veriler yüklendi; sayfalar yenileniyor.",
                "FIT", MessageBoxButtons.OK, MessageBoxIcon.Information);
            ReloadAll();
        }
        catch (Exception ex)
        {
            Cursor = Cursors.Default;
            if (invoker is not null) invoker.Enabled = true;
            MessageBox.Show(this,
                "Veritabanı kurulamadı:\n" + Ui.FriendlyError(ex) +
                "\n\nSQL Server çalışıyor mu ve sunucu adı doğru mu? \"Bağlantı Ayarları\" penceresinden kontrol edebilirsiniz.",
                "FIT", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
