using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using HoSoMat.AI;
using HoSoMat.AI.Llm;
using HoSoMat.BLL;
using HoSoMat.BLL.Exceptions;
using HoSoMat.DAL;
using HoSoMat.DTO;
using HoSoMat.GUI.Services;
using HoSoMat.GUI.ViewModels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HoSoMat.GUI;

/// <summary>Composition root: đọc cấu hình, đăng ký DI, mở cửa sổ chính và bắt lỗi toàn cục.</summary>
public partial class App : Application
{
    private const string ChuoiKetNoiMacDinh =
        "Server=localhost;Database=HoSoMatDB;Trusted_Connection=True;TrustServerCertificate=True";

    private ServiceProvider? _dichVu;
    private IServiceScope? _phamVi;
    private bool _dangBaoLoi;

    // Đặt văn hóa ở constructor: thay đổi CultureInfo bên trong phương thức async sẽ không được giữ lại.
    public App() => DatVanHoaVietNam();

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += XuLyLoiGiaoDien;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Debug.WriteLine(args.Exception);
            args.SetObserved();
        };

        MainViewModel vmChinh;
        try
        {
            _dichVu = DungDichVu(DocCauHinh());
            // Desktop: một phạm vi DI cho cả cửa sổ, dùng lại qua đăng xuất/đăng nhập (PhienLamViec và service nghiệp vụ là scoped).
            _phamVi = _dichVu.CreateScope();
            vmChinh = _phamVi.ServiceProvider.GetRequiredService<MainViewModel>();
            MainWindow = _phamVi.ServiceProvider.GetRequiredService<MainWindow>();
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            MessageBox.Show(
                "Không khởi động được ứng dụng. Hãy kiểm tra tệp appsettings.json.\n\n" + ex.GetBaseException().Message,
                "Hồ Sơ Mật", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        await vmChinh.KhoiDongAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _phamVi?.Dispose();
        _dichVu?.Dispose();
        base.OnExit(e);
    }

    /// <summary>appsettings.json cạnh tệp chạy, ghi đè được bằng biến môi trường tiền tố HOSOMAT_.</summary>
    private static IConfiguration DocCauHinh()
        => new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables(prefix: "HOSOMAT_")
            .Build();

    private static ServiceProvider DungDichVu(IConfiguration cauHinh)
    {
        var chuoiKetNoi = cauHinh.GetConnectionString("HoSoMatDB");
        if (string.IsNullOrWhiteSpace(chuoiKetNoi)) chuoiKetNoi = ChuoiKetNoiMacDinh;

        // Khóa Claude không đọc từ appsettings: ClaudeLlmClient tự đọc biến môi trường ANTHROPIC_API_KEY.
        var ketNoiAI = new CauHinhKetNoiAI();
        var ollamaUrl = cauHinh["AI:OllamaUrl"];
        ketNoiAI.OllamaUrl = string.IsNullOrWhiteSpace(ollamaUrl) ? MacDinhAI.OllamaUrl : ollamaUrl.Trim();
        if (int.TryParse(cauHinh["AI:OllamaKeepAlivePhut"], out var soPhut) && soPhut >= 0)
            ketNoiAI.OllamaKeepAlivePhut = soPhut;

        var services = new ServiceCollection();
        services.AddHoSoMatDAL(chuoiKetNoi)
            .AddHoSoMatBLL()
            .AddHoSoMatAI(ketNoiAI);

        services.AddSingleton<IHopThoai, HopThoai>();
        // Scoped: DieuHuong nhận IServiceProvider của phạm vi nên ViewModel tạo ra dùng đúng phiên đăng nhập.
        services.AddScoped<IDieuHuong, DieuHuong>();
        services.AddScoped<MainViewModel>();
        services.AddScoped<MainWindow>();
        // ViewModel màn hình KHÔNG đăng ký: DieuHuong tạo mới bằng ActivatorUtilities.

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    /// <summary>Ngày giờ, số trong binding và DatePicker hiển thị theo kiểu Việt Nam.</summary>
    private static void DatVanHoaVietNam()
    {
        var vanHoa = CultureInfo.GetCultureInfo("vi-VN");
        CultureInfo.DefaultThreadCurrentCulture = vanHoa;
        CultureInfo.CurrentCulture = vanHoa;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(vanHoa.IetfLanguageTag)));
    }

    private void XuLyLoiGiaoDien(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        Debug.WriteLine(e.Exception);

        // Lỗi giao diện có thể lặp ở mỗi lần vẽ lại: không mở chồng nhiều hộp thoại.
        if (_dangBaoLoi) return;
        _dangBaoLoi = true;

        var noiDung = e.Exception is NghiepVuException
            ? e.Exception.Message
            : "Đã xảy ra lỗi không mong muốn:\n" + e.Exception.GetBaseException().Message;
        try
        {
            var hopThoai = _dichVu?.GetService<IHopThoai>();
            if (hopThoai is null) MessageBox.Show(noiDung, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            else hopThoai.Loi(noiDung);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            MessageBox.Show(noiDung, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangBaoLoi = false;
        }
    }
}
