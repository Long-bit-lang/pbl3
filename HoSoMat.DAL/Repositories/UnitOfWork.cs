using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace HoSoMat.DAL.Repositories;

/// <summary>
/// Đơn vị công việc: bọc MỘT <see cref="HoSoMatDbContext"/> sống ngắn. Mọi repository dùng chung context này,
/// thực thể đọc ra được theo dõi thay đổi; BLL sửa rồi gọi <see cref="SaveChangesAsync"/>.
/// Hủy UoW (<c>await using</c>) sẽ hủy context.
/// </summary>
public sealed class UnitOfWork : IUnitOfWork
{
    private readonly HoSoMatDbContext _db;

    // Repository được tạo lười (chỉ khi dùng tới).
    private ITaiKhoanRepository? _taiKhoan;
    private IVaiTroRepository? _vaiTro;
    private IVuAnRepository? _vuAn;
    private ILuotChoiRepository? _luotChoi;
    private IThamVanRepository? _thamVan;
    private IBanNhapRepository? _banNhap;
    private ICauHinhAIRepository? _cauHinhAI;
    private IAgentLogRepository? _agentLog;
    private ICauTraLoiDuPhongRepository? _cauTraLoiDuPhong;
    private IBangXepHangRepository? _bangXepHang;

    public UnitOfWork(HoSoMatDbContext db) => _db = db;

    public ITaiKhoanRepository TaiKhoan => _taiKhoan ??= new TaiKhoanRepository(_db);
    public IVaiTroRepository VaiTro => _vaiTro ??= new VaiTroRepository(_db);
    public IVuAnRepository VuAn => _vuAn ??= new VuAnRepository(_db);
    public ILuotChoiRepository LuotChoi => _luotChoi ??= new LuotChoiRepository(_db);
    public IThamVanRepository ThamVan => _thamVan ??= new ThamVanRepository(_db);
    public IBanNhapRepository BanNhap => _banNhap ??= new BanNhapRepository(_db);
    public ICauHinhAIRepository CauHinhAI => _cauHinhAI ??= new CauHinhAIRepository(_db);
    public IAgentLogRepository AgentLog => _agentLog ??= new AgentLogRepository(_db);
    public ICauTraLoiDuPhongRepository CauTraLoiDuPhong => _cauTraLoiDuPhong ??= new CauTraLoiDuPhongRepository(_db);
    public IBangXepHangRepository BangXepHang => _bangXepHang ??= new BangXepHangRepository(_db);

    public void Them<T>(T thucThe) where T : class => _db.Set<T>().Add(thucThe);

    public void ThemNhieu<T>(IEnumerable<T> thucThes) where T : class => _db.Set<T>().AddRange(thucThes);

    public void Xoa<T>(T thucThe) where T : class => _db.Set<T>().Remove(thucThe);

    public void XoaNhieu<T>(IEnumerable<T> thucThes) where T : class => _db.Set<T>().RemoveRange(thucThes);

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);

    public async Task<IGiaoDich> BatDauGiaoDichAsync(CancellationToken ct = default)
    {
        // Đã có giao dịch đang mở trên context này: trả về giao dịch "lồng" không làm gì,
        // giao dịch ngoài cùng quyết định xác nhận hay hoàn tác.
        if (_db.Database.CurrentTransaction is not null)
            return new GiaoDich(null);

        var giaoDich = await _db.Database.BeginTransactionAsync(ct);
        return new GiaoDich(giaoDich);
    }

    public ValueTask DisposeAsync() => _db.DisposeAsync();
}

/// <summary>Tạo <see cref="UnitOfWork"/> mới, mỗi UoW một DbContext lấy từ <see cref="IDbContextFactory{TContext}"/>.</summary>
public sealed class UnitOfWorkFactory : IUnitOfWorkFactory
{
    private readonly IDbContextFactory<HoSoMatDbContext> _dbFactory;

    public UnitOfWorkFactory(IDbContextFactory<HoSoMatDbContext> dbFactory) => _dbFactory = dbFactory;

    public IUnitOfWork Tao() => new UnitOfWork(_dbFactory.CreateDbContext());
}

/// <summary>
/// Bọc <see cref="IDbContextTransaction"/>. Nếu bị hủy (Dispose) mà chưa <see cref="XacNhanAsync"/>
/// thì tự hoàn tác. Khi <c>giaoDich</c> là null (giao dịch lồng) mọi thao tác đều không làm gì.
/// </summary>
public sealed class GiaoDich : IGiaoDich
{
    private readonly IDbContextTransaction? _giaoDich;
    private bool _daKetThuc;

    public GiaoDich(IDbContextTransaction? giaoDich) => _giaoDich = giaoDich;

    public async Task XacNhanAsync(CancellationToken ct = default)
    {
        if (_giaoDich is null || _daKetThuc)
            return;
        await _giaoDich.CommitAsync(ct);
        _daKetThuc = true;
    }

    public async Task HoanTacAsync(CancellationToken ct = default)
    {
        if (_giaoDich is null || _daKetThuc)
            return;
        _daKetThuc = true;
        await _giaoDich.RollbackAsync(ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_giaoDich is null)
            return;

        if (!_daKetThuc)
        {
            _daKetThuc = true;
            try
            {
                await _giaoDich.RollbackAsync();
            }
            catch (Exception)
            {
                // Kết nối có thể đã hỏng: hủy giao dịch bên dưới cũng khiến SQL Server tự hoàn tác,
                // nên không ném lỗi từ Dispose (tránh che mất ngoại lệ gốc của nghiệp vụ).
            }
        }
        await _giaoDich.DisposeAsync();
    }
}
