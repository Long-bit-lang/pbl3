using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Services;
using HoSoMat.BLL.Validators;
using Microsoft.Extensions.DependencyInjection;

namespace HoSoMat.BLL;

/// <summary>Đăng ký tầng BLL vào DI container (gọi từ composition root, sau AddHoSoMatDAL).</summary>
public static class BllServiceCollectionExtensions
{
    /// <summary>
    /// Service không giữ trạng thái (mỗi thao tác tự mở một UnitOfWork) là singleton. <see cref="PhienLamViec"/> là
    /// người dùng đang đăng nhập nên là scoped – desktop một phạm vi cho cả cửa sổ, web một phạm vi cho mỗi mạch
    /// Blazor – và các service đọc người dùng từ phiên cũng là scoped, để người dùng này không thấy phiên của người khác.
    /// Các interface agent (INpcAgent, IAssistantAgent, IJudgeAgent, ICaseWriterAgent, IKiemTraKetNoiAI)
    /// do tầng AI đăng ký (AddHoSoMatAI).
    /// </summary>
    public static IServiceCollection AddHoSoMatBLL(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<CaseValidator>();
        services.AddSingleton<GioiHanYeuCauAI>();
        services.AddSingleton<GioiHanDangNhap>();
        services.AddSingleton<GioiHanDoiEmail>();

        // Dịch vụ hệ thống dùng cho tầng AI (công cụ của agent, nhật ký, cấu hình): nhận người dùng qua tham số.
        services.AddSingleton<INhatKyAgentService, NhatKyAgentService>();
        services.AddSingleton<IDieuTraService, DieuTraService>();

        // Phiên đăng nhập và dịch vụ nghiệp vụ cho giao diện
        services.AddScoped<PhienLamViec>();
        services.AddScoped<AuthService>();
        services.AddScoped<GameService>();
        services.AddScoped<CaseService>();
        services.AddScoped<DraftService>();
        services.AddScoped<AdminService>();
        return services;
    }
}
