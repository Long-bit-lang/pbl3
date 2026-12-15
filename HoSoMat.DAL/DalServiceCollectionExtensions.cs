using HoSoMat.DAL.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HoSoMat.DAL;

/// <summary>Đăng ký tầng DAL vào DI container (gọi từ composition root của GUI).</summary>
public static class DalServiceCollectionExtensions
{
    /// <summary>
    /// Đăng ký <see cref="IDbContextFactory{TContext}"/> cho <see cref="HoSoMatDbContext"/> (SQL Server)
    /// và <see cref="IUnitOfWorkFactory"/> (singleton).
    /// Không bật EnableRetryOnFailure: chiến lược thử lại xung đột với giao dịch do người dùng tự mở.
    /// </summary>
    public static IServiceCollection AddHoSoMatDAL(this IServiceCollection services, string chuoiKetNoi)
    {
        if (string.IsNullOrWhiteSpace(chuoiKetNoi))
            throw new ArgumentException("Chưa cấu hình chuỗi kết nối CSDL (ConnectionStrings:HoSoMatDB).", nameof(chuoiKetNoi));

        services.AddDbContextFactory<HoSoMatDbContext>(o => o.UseSqlServer(chuoiKetNoi));
        services.AddSingleton<IUnitOfWorkFactory, UnitOfWorkFactory>();
        return services;
    }
}
