using System.Reflection;
using Autodesk.Revit.UI;
using BoredpileRebarBuilder.BridgeTools.Commands;
using BoredpileRebarBuilder.Column.Commands;
using BoredpileRebarBuilder.Commands;
using BoredpileRebarBuilder.PedestalLrb.Commands;
using BoredpileRebarBuilder.Pierhead.Commands;
using BoredpileRebarBuilder.Pilecap.Commands;
using BoredpileRebarBuilder.Ribbon;

namespace BoredpileRebarBuilder;

/// <summary>
/// Revit 2025 / 2026 / 2027 external application registering the "HBR 2 Rebar" ribbon tab, grouped into four
/// clean panels: Struktur Rebar, View &amp; Sheet, Anotasi, dan Schedule.
/// Icons are rendered programmatically at startup via <see cref="RibbonIcons"/>.
/// </summary>
public sealed class App : IExternalApplication
{
    private const string TabName = "HBR 2 Rebar";

    private const string StructurePanelName = "Struktur Rebar";
    private const string ViewPanelName = "View & Sheet";
    private const string AnnotationPanelName = "Anotasi";
    private const string SchedulePanelName = "Schedule";

    public Result OnStartup(UIControlledApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);

        try
        {
            BuildStructurePanel(GetOrCreatePanel(application, TabName, StructurePanelName));
            BuildViewPanel(GetOrCreatePanel(application, TabName, ViewPanelName));
            BuildAnnotationPanel(GetOrCreatePanel(application, TabName, AnnotationPanelName));
            BuildSchedulePanel(GetOrCreatePanel(application, TabName, SchedulePanelName));
            return Result.Succeeded;
        }
        catch (Exception ex)
        {
            ShowStartupError(ex);
            return Result.Failed;
        }
    }

    public Result OnShutdown(UIControlledApplication application) => Result.Succeeded;

    /// <summary>
    /// Creates the requested tab when needed and returns the named panel, reusing an existing
    /// one when the add-in is reloaded inside the same Revit session.
    /// </summary>
    private static RibbonPanel GetOrCreatePanel(
        UIControlledApplication application,
        string tabName,
        string panelName)
    {
        try
        {
            application.CreateRibbonTab(tabName);
        }
        catch (Autodesk.Revit.Exceptions.ArgumentException)
        {
            // Tab already exists (add-in reloaded or another tool created it) - reuse it.
        }

        List<RibbonPanel> panels;
        try
        {
            panels = application.GetRibbonPanels(tabName);
        }
        catch (Exception)
        {
            panels = [];
        }

        foreach (RibbonPanel existing in panels)
        {
            if (string.Equals(existing.Name, panelName, StringComparison.Ordinal))
            {
                return existing;
            }
        }

        return application.CreateRibbonPanel(tabName, panelName);
    }

    // ---------------------------------------------------------------- panels

    private static void BuildStructurePanel(RibbonPanel panel)
    {
        var foundationGroup = new PulldownButtonData(
            "HBR2.Group.Fondasi",
            "Rebar\nFondasi")
        {
            ToolTip = "Kumpulan builder tulangan struktur bawah (fondasi).",
            LongDescription =
                "Kelompok pembesian struktur bawah:\n" +
                "• Boredpile Rebar - tulangan tiang bor lengkap.\n" +
                "• Pilecap Rebar - tulangan pilecap lengkap.",
            Image = RibbonIcons.CreateFoundationGroupIcon(16),
            LargeImage = RibbonIcons.CreateFoundationGroupIcon(32)
        };

        if (panel.AddItem(foundationGroup) is PulldownButton foundationPulldown)
        {
            AddPushButton(
                foundationPulldown,
                "HBR2.Boredpile",
                "Boredpile\nRebar",
                typeof(BuildBoredpileRebarCommand),
                "Buat tulangan boredpile lengkap (besi utama, spiral zona, sengkang pengaku, dan stek atas B5).",
                "Membuat pembesian boredpile dari parameter elemen atau preset:\n" +
                "• Besi utama sesuai jumlah dan diameter desain.\n" +
                "• Spiral/sengkang per zona dengan jarak bertingkat.\n" +
                "• Sengkang pengaku dan stek atas B5 ke pilecap.\n" +
                "Preset JSON terakhir akan diingat untuk pekerjaan berikutnya.",
                RibbonIcons.CreateBoredpileIcon);

            AddPushButton(
                foundationPulldown,
                "HBR2.Pilecap",
                "Pilecap\nRebar",
                typeof(BuildPilecapRebarCommand),
                "Buat tulangan pilecap lengkap (tulangan atas C1/C2, bawah C3/C4, pinggang C5, geser C6, dan cakar ayam C7).",
                "Membuat seluruh markah pembesian pilecap dalam satu kali jalan:\n" +
                "• Tulangan atas C1/C2 dan tulangan bawah C3/C4.\n" +
                "• Tulangan pinggang C5 dan tulangan geser C6.\n" +
                "• Cakar ayam / support chair C7.\n" +
                "Tulangan otomatis diberi markah dan siap di-tag maupun di-schedule.",
                RibbonIcons.CreatePilecapIcon);
        }

        var superstructureGroup = new PulldownButtonData(
            "HBR2.Group.StrukturAtas",
            "Struktur\nAtas")
        {
            ToolTip = "Kumpulan builder tulangan struktur atas.",
            LongDescription =
                "Kelompok pembesian struktur atas:\n" +
                "• Column Rebar - tulangan kolom/pier.\n" +
                "• Pierhead Rebar - tulangan pierhead.\n" +
                "• Pedestal LRB - tulangan pedestal LRB.",
            Image = RibbonIcons.CreateSuperstructureGroupIcon(16),
            LargeImage = RibbonIcons.CreateSuperstructureGroupIcon(32)
        };

        if (panel.AddItem(superstructureGroup) is PulldownButton superstructurePulldown)
        {
            AddPushButton(
                superstructurePulldown,
                "HBR2.Column",
                "Column\nRebar",
                typeof(BuildColumnRebarCommand),
                "Buat tulangan kolom/pier lengkap (tulangan utama 3-tier P1/P2, sengkang U-hoop P3, dan cross-tie P4/P5).",
                "Membuat pembesian kolom atau pier bertingkat:\n" +
                "• Tulangan utama 3-tier P1/P2 dengan sambungan lewatan.\n" +
                "• Sengkang U-hoop P3 sesuai zona.\n" +
                "• Cross-tie P4/P5 untuk pengikat inti.\n" +
                "Hasil siap di-tag, di-schedule, dan digambar shop drawing.",
                RibbonIcons.CreateColumnIcon);

            AddPushButton(
                superstructurePulldown,
                "HBR2.Pierhead",
                "Pierhead\nRebar",
                typeof(BuildPierheadRebarCommand),
                "Buat tulangan pierhead lengkap (18 markah H1-1..H7, varying freeform haunch stirrups, filter 3D warna, dan batch CSV 400+ pier).",
                "Membuat pembesian pierhead secara menyeluruh:\n" +
                "• 18 markah H1-1 hingga H7 termasuk sengkang haunch varying (freeform).\n" +
                "• Filter 3D berwarna per markah agar mudah diperiksa.\n" +
                "• Dukungan batch CSV untuk 400+ pier sekaligus.\n" +
                "Cocok untuk pekerjaan pierhead massal pada proyek jalan tol.",
                RibbonIcons.CreatePierheadIcon);

            AddPushButton(
                superstructurePulldown,
                "HBR2.PedestalLrb",
                "Pedestal LRB",
                typeof(BuildPedestalLrbRebarCommand),
                "Buat tulangan Pedestal LRB lengkap (U-bar B1 LRB & B2 tertanam ke pierhead, sengkang B3, B4, B5).",
                "Membuat pembesian pedestal Lead Rubber Bearing (LRB):\n" +
                "• U-bar B1 (LRB) dan B2 yang tertanam ke pierhead.\n" +
                "• Sengkang B3, B4, dan B5 sesuai detail desain.\n" +
                "Posisi tulangan mengikuti soffit box girder di atas pedestal.",
                RibbonIcons.CreatePedestalLrbIcon);
        }
    }

    private static void BuildViewPanel(RibbonPanel panel)
    {
        AddPushButton(
            panel,
            "HBR2.GenerateViews",
            "Buat View\nStruktur",
            typeof(GenerateViewsCommand),
            "Membuat view tampak, potongan, dan 3D otomatis untuk Bored Pile, Pile Cap, Kolom, " +
            "Pierhead, atau Pedestal LRB, lengkap dengan sheet dan title block.",
            "Membuat paket view struktur secara otomatis dari elemen beton yang dipilih (5 preset):\n" +
            "• Bored Pile - tampak samping, potongan horizontal pada setiap zona sambungan besi, dan 3D isometrik.\n" +
            "• Pile Cap - tampak atas, potongan memanjang, potongan melintang, dan 3D isometrik.\n" +
            "• Kolom - tampak depan, potongan horizontal pada setiap zona sambungan besi, dan 3D isometrik.\n" +
            "• Pierhead - tampak atas, tampak depan, potongan melintang dan memanjang, dan 3D isometrik.\n" +
            "• Pedestal LRB - tampak atas, potongan melintang dan memanjang, dan 3D isometrik.\n" +
            "Preset dideteksi otomatis dari kategori, family, tipe, dan Mark elemen, dan masih bisa diganti " +
            "di dialog. View diberi nama, skala, dan template sesuai pengaturan, lalu disusun otomatis pada sheet " +
            "baru dengan title block pilihan. Prefix nama view diambil dari parameter Mark elemen.",
            RibbonIcons.CreateViewGeneratorIcon);
    }

    private static void BuildAnnotationPanel(RibbonPanel panel)
    {
        AddPushButton(
            panel,
            "HBR2.AutoTag",
            "Auto Tag\nTulangan",
            typeof(AutoRebarTagCommand),
            "Menempatkan tag tulangan dan Multi-Rebar Annotation secara otomatis pada pembesian jembatan.",
            "Memindai view denah, potongan, elevasi, atau detail yang aktif untuk mencari tulangan, " +
            "lalu menempatkan Multi-Rebar Annotation atau tag kategori pada rail paper-space yang bersih " +
            "di luar elemen beton. Pengaturan strategi, tipe, dan jarak terakhir akan diingat.",
            RibbonIcons.CreateAutoTagIcon);
    }

    private static void BuildSchedulePanel(RibbonPanel panel)
    {
        AddPushButton(
            panel,
            "HBR2.RebarSchedule",
            "Rebar\nSchedule",
            typeof(RebarScheduleCommand),
            "Membuat jadwal pembesian (BBS) dengan kolom yang bisa dikustomisasi, Rebar Schedule native, dan export Excel / CSV / HTML.",
            "Menghitung bar bending schedule (BBS) dari tulangan Structural Rebar sesuai cakupan yang dipilih:\n" +
            "• Kolom tabel bisa dicentang, judul header diganti bebas, dan urutannya diatur sendiri.\n" +
            "• Gambar bentuk memakai Rebar Shape native (Bending Detail) langsung dari Revit.\n" +
            "• Jumlah batang, panjang potong, total panjang, dan total berat dihitung otomatis.\n" +
            "• Output: Rebar Schedule native di Revit, atau file Excel (.xlsx), CSV (.csv), " +
            "dan HTML siap cetak / PDF.\n" +
            "Pengaturan kolom, cakupan, dan format export terakhir akan diingat.",
            RibbonIcons.CreateScheduleIcon);
    }

    // ---------------------------------------------------------------- helpers

    private static void AddPushButton(
        RibbonPanel panel,
        string name,
        string text,
        Type commandType,
        string toolTip,
        string longDescription,
        Func<int, System.Windows.Media.Imaging.BitmapSource> iconFactory)
    {
        PushButtonData buttonData = CreateButtonData(name, text, commandType, toolTip, longDescription, iconFactory);

        if (panel.AddItem(buttonData) is not PushButton)
        {
            throw new InvalidOperationException($"Tombol ribbon '{text.Replace('\n', ' ')}' tidak dapat dibuat.");
        }
    }

    private static void AddPushButton(
        PulldownButton pulldown,
        string name,
        string text,
        Type commandType,
        string toolTip,
        string longDescription,
        Func<int, System.Windows.Media.Imaging.BitmapSource> iconFactory)
    {
        PushButtonData buttonData = CreateButtonData(name, text, commandType, toolTip, longDescription, iconFactory);

        if (pulldown.AddPushButton(buttonData) is not PushButton)
        {
            throw new InvalidOperationException($"Tombol pulldown '{text.Replace('\n', ' ')}' tidak dapat dibuat.");
        }
    }

    private static PushButtonData CreateButtonData(
        string name,
        string text,
        Type commandType,
        string toolTip,
        string longDescription,
        Func<int, System.Windows.Media.Imaging.BitmapSource> iconFactory)
    {
        string? commandClass = commandType.FullName;
        if (string.IsNullOrWhiteSpace(commandClass))
        {
            throw new InvalidOperationException($"Tipe perintah '{commandType.Name}' tidak memiliki nama kelas lengkap.");
        }

        return new PushButtonData(
            name,
            text,
            Assembly.GetExecutingAssembly().Location,
            commandClass)
        {
            ToolTip = toolTip,
            LongDescription = longDescription,
            Image = iconFactory(16),
            LargeImage = iconFactory(32)
        };
    }

    private static void ShowStartupError(Exception ex)
    {
        TaskDialog dialog = new("HBR 2 Rebar")
        {
            MainIcon = TaskDialogIcon.TaskDialogIconWarning,
            MainInstruction = "Tab ribbon 'HBR 2 Rebar' tidak dapat dibuat.",
            MainContent =
                "Add-in berhasil dimuat, tetapi tab atau tombol ribbon-nya tidak terbentuk. " +
                "Tutup Revit, jalankan ulang skrip instalasi (scripts\\install-addin.ps1), " +
                "lalu buka Revit kembali.",
            ExpandedContent = ex.ToString(),
            CommonButtons = TaskDialogCommonButtons.Close
        };

        dialog.Show();
    }
}
