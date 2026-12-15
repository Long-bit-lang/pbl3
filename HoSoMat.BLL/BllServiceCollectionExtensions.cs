using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Services;
using HoSoMat.BLL.Validators;
using Microsoft.Extensions.DependencyInjection;

namespace HoSoMat.BLL;

/// <summary>Đăng ký tầng BLL vào DI container (gọi từ composition root của GUI, sau AddHoSoMatDAL).</summary>
public static class BllServiceCollectionExtensions
{
    /// <summary>
    /// Mọi service đều là singleton: chúng không giữ trạng thái riêng (mỗi thao tác tự mở một UnitOfWork),
    /// riêng <see cref="PhienLamViec"/> là phiên đăng nhập dùng chung của cả ứng dụng.
    /// Các interface agent (INpcAgent, IAssistantAgent, IJudgeAgent, ICaseWriterAgent, IKiemTraKetNoiAI)
    /// do tầng AI đăng ký (AddHoSoMatAI).
    /// </summary>
    public static IServiceCollection AddHoSoMatBLL(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<PhienLamViec>();
        services.AddSingleton<CaseValidator>();

        // Dịch vụ hệ thống dùng cho tầng AI (công cụ của agent, nhật ký, cấu hình)
        services.AddSingleton<INhatKyAgentService, NhatKyAgentService>();
        services.AddSingleton<IDieuTraService, DieuTraService>();

        // Dịch vụ nghiệp vụ cho giao diện
        services.AddSingleton<AuthService>();
        services.AddSingleton<GameService>();
        services.AddSingleton<CaseService>();
        services.AddSingleton<DraftService>();
        services.AddSingleton<AdminService>();
        return services;
    }
}
