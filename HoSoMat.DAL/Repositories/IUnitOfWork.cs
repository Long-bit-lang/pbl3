namespace HoSoMat.DAL.Repositories;

/// <summary>
/// Một đơn vị công việc = một DbContext sống ngắn. Mọi repository trong cùng UoW dùng chung context,
/// thực thể đọc ra được theo dõi thay đổi; gọi <see cref="SaveChangesAsync"/> để lưu.
/// Cách dùng: <c>await using var uow = _uowFactory.Tao();</c>
/// </summary>
public interface IUnitOfWork : IAsyncDisposable
{
    ITaiKhoanRepository TaiKhoan { get; }
    IVaiTroRepository VaiTro { get; }
    IVuAnRepository VuAn { get; }
    ILuotChoiRepository LuotChoi { get; }
    IThamVanRepository ThamVan { get; }
    IBanNhapRepository BanNhap { get; }
    ICauHinhAIRepository CauHinhAI { get; }
    IAgentLogRepository AgentLog { get; }
    ICauTraLoiDuPhongRepository CauTraLoiDuPhong { get; }
    IBangXepHangRepository BangXepHang { get; }

    /// <summary>Thêm thực thể mới (bất kỳ bảng nào) vào context.</summary>
    void Them<T>(T thucThe) where T : class;
    void ThemNhieu<T>(IEnumerable<T> thucThes) where T : class;
    /// <summary>Đánh dấu xóa thực thể.</summary>
    void Xoa<T>(T thucThe) where T : class;
    void XoaNhieu<T>(IEnumerable<T> thucThes) where T : class;

    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Bắt đầu giao dịch. Nếu Dispose mà chưa XacNhanAsync thì tự hoàn tác.</summary>
    Task<IGiaoDich> BatDauGiaoDichAsync(CancellationToken ct = default);
}

public interface IGiaoDich : IAsyncDisposable
{
    Task XacNhanAsync(CancellationToken ct = default);
    Task HoanTacAsync(CancellationToken ct = default);
}

public interface IUnitOfWorkFactory
{
    IUnitOfWork Tao();
}
