using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.DAL.Repositories;

/// <summary>Hiện thực <see cref="IVuAnRepository"/>: vụ án và toàn bộ nội dung con.</summary>
public class VuAnRepository : IVuAnRepository
{
    private readonly HoSoMatDbContext _db;

    public VuAnRepository(HoSoMatDbContext db) => _db = db;

    // ===================== Vụ án =====================

    public Task<List<VuAn>> LayDaXuatBanAsync(CancellationToken ct = default)
        => _db.VuAns
            .Include(v => v.NhanVats)
            .Include(v => v.NguoiTao)
            .Where(v => v.TrangThai == TrangThaiVuAn.XuatBan)
            .OrderBy(v => v.MaVuAn)
            .ToListAsync(ct);

    public Task<List<VuAn>> LayTheoNguoiTaoAsync(int maTaiKhoan, CancellationToken ct = default)
        => _db.VuAns
            .Include(v => v.NhanVats)
            .Include(v => v.NguoiTao)
            .Where(v => v.MaNguoiTao == maTaiKhoan)
            .OrderByDescending(v => v.NgayTao)
            .ThenByDescending(v => v.MaVuAn)
            .ToListAsync(ct);

    public Task<VuAn?> LayTheoIdAsync(int maVuAn, CancellationToken ct = default)
        => _db.VuAns
            .Include(v => v.NguoiTao)
            .FirstOrDefaultAsync(v => v.MaVuAn == maVuAn, ct);

    public Task<VuAn?> LayDayDuAsync(int maVuAn, CancellationToken ct = default)
        => DayDu(_db.VuAns).FirstOrDefaultAsync(v => v.MaVuAn == maVuAn, ct);

    public Task<VuAn?> LayDayDuKhongTheoDoiAsync(int maVuAn, CancellationToken ct = default)
        => DayDu(_db.VuAns.AsNoTracking()).FirstOrDefaultAsync(v => v.MaVuAn == maVuAn, ct);

    /// <summary>Kèm mọi nội dung của vụ án.</summary>
    private static IQueryable<VuAn> DayDu(IQueryable<VuAn> vuAns)
        => vuAns
            .Include(v => v.NguoiTao)
            .Include(v => v.HungThu)
            .Include(v => v.DiaDiems.OrderBy(d => d.MaDiaDiem))
            .Include(v => v.NhanVats.OrderBy(n => n.MaNhanVat))
                .ThenInclude(n => n.BiMats.OrderBy(b => b.MaBiMat))
            .Include(v => v.NhanVats)
                .ThenInclude(n => n.KyUcs.OrderBy(k => k.MaKyUc))
            .Include(v => v.ManhMois.OrderBy(m => m.MaManhMoi))
            .Include(v => v.DongThoiGians.OrderBy(d => d.ThoiDiem).ThenBy(d => d.MaSuKien))
            // Nhiều tập con: tách thành nhiều câu truy vấn để tránh "bùng nổ" tích Đề-các
            .AsSplitQuery();

    public Task<bool> CoLuotChoiCuaNguoiKhacAsync(int maVuAn, int maTacGia, CancellationToken ct = default)
        => _db.LuotChois.AnyAsync(l => l.MaVuAn == maVuAn && l.MaTaiKhoan != maTacGia, ct);

    public async Task XoaLuotChoiAsync(int maVuAn, int maTaiKhoan, CancellationToken ct = default)
    {
        var cacLuot = _db.LuotChois.Where(l => l.MaVuAn == maVuAn && l.MaTaiKhoan == maTaiKhoan);
        var maLuot = cacLuot.Select(l => l.MaLuotChoi);
        var maPhien = _db.PhienThamVans.Where(p => maLuot.Contains(p.MaLuotChoi)).Select(p => p.MaPhien);

        // Mọi khóa ngoại đều Restrict: xóa con trước, cha sau.
        await _db.TinNhans.Where(t => maPhien.Contains(t.MaPhien)).ExecuteDeleteAsync(ct);
        await _db.PhienThamVans.Where(p => maLuot.Contains(p.MaLuotChoi)).ExecuteDeleteAsync(ct);
        await _db.ManhMoiDaThus.Where(m => maLuot.Contains(m.MaLuotChoi)).ExecuteDeleteAsync(ct);
        await _db.ThaiDoNPCs.Where(t => maLuot.Contains(t.MaLuotChoi)).ExecuteDeleteAsync(ct);
        await _db.KetLuans.Where(k => maLuot.Contains(k.MaLuotChoi)).ExecuteDeleteAsync(ct);
        await _db.GoiYDaNhans.Where(g => maLuot.Contains(g.MaLuotChoi)).ExecuteDeleteAsync(ct);
        await _db.AgentLogs.Where(a => a.MaLuotChoi != null && maLuot.Contains(a.MaLuotChoi.Value))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.MaLuotChoi, (int?)null), ct);
        await cacLuot.ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Xóa vụ án cùng mọi bảng con (kể cả CauTraLoiDuPhong của nhân vật); bản nháp đã sinh ra vụ án
    /// được giữ lại nhưng bỏ liên kết MaVuAnTao. Chưa SaveChanges.
    /// Lưu ý: để gỡ liên kết vòng VuAn.MaHungThu ↔ NhanVat, phương thức chạy NGAY một lệnh UPDATE
    /// đặt MaHungThu = NULL (EF không tự phá vòng phụ thuộc khi xóa cả hai phía trong một lần lưu).
    /// Nên gọi trong giao dịch (<see cref="IUnitOfWork.BatDauGiaoDichAsync"/>) để hoàn tác được trọn vẹn.
    /// Dữ liệu lượt chơi không bị xóa: nếu vụ án còn lượt chơi thì SaveChanges sẽ lỗi khóa ngoại
    /// (lượt chơi thử của tác giả xóa trước bằng <see cref="XoaLuotChoiAsync"/>).
    /// </summary>
    public async Task XoaDayDuAsync(int maVuAn, CancellationToken ct = default)
    {
        var vuAn = await _db.VuAns.FirstOrDefaultAsync(v => v.MaVuAn == maVuAn, ct);
        if (vuAn is null)
            return;

        // 1. Gỡ liên kết vòng: UPDATE VuAn SET MaHungThu = NULL (thực thi ngay).
        var entry = _db.Entry(vuAn);
        var maHungThu = entry.Property(v => v.MaHungThu);
        if (maHungThu.OriginalValue is not null || vuAn.MaHungThu is not null)
        {
            await _db.VuAns
                .Where(v => v.MaVuAn == maVuAn)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.MaHungThu, (int?)null), ct);

            // Đồng bộ bộ theo dõi thay đổi với CSDL (giá trị gốc = NULL) để EF không còn thấy vòng phụ thuộc.
            vuAn.HungThu = null;
            maHungThu.CurrentValue = null;
            maHungThu.OriginalValue = null;
        }

        // 2. Nạp các bảng con. Đánh dấu xóa theo thứ tự con trước, cha sau
        //    (khi lưu EF cũng tự sắp xếp các lệnh DELETE theo khóa ngoại).
        var cauDuPhong = await _db.CauTraLoiDuPhongs
            .Where(c => c.NhanVat != null && c.NhanVat.MaVuAn == maVuAn).ToListAsync(ct);
        var kyUcs = await _db.KyUcs.Where(k => k.NhanVat.MaVuAn == maVuAn).ToListAsync(ct);
        var biMats = await _db.BiMats.Where(b => b.NhanVat.MaVuAn == maVuAn).ToListAsync(ct);
        var suKiens = await _db.DongThoiGians.Where(d => d.MaVuAn == maVuAn).ToListAsync(ct);
        var manhMois = await _db.ManhMois.Where(m => m.MaVuAn == maVuAn).ToListAsync(ct);
        var nhanVats = await _db.NhanVats.Where(n => n.MaVuAn == maVuAn).ToListAsync(ct);
        var diaDiems = await _db.DiaDiems.Where(d => d.MaVuAn == maVuAn).ToListAsync(ct);

        // Bản nháp đã sinh ra vụ án này: giữ lại lịch sử duyệt, chỉ bỏ liên kết.
        var banNhaps = await _db.BanNhapVuAns.Where(b => b.MaVuAnTao == maVuAn).ToListAsync(ct);
        foreach (var banNhap in banNhaps)
        {
            banNhap.VuAnTao = null;
            banNhap.MaVuAnTao = null;
        }

        _db.CauTraLoiDuPhongs.RemoveRange(cauDuPhong);
        _db.KyUcs.RemoveRange(kyUcs);
        _db.BiMats.RemoveRange(biMats);
        _db.DongThoiGians.RemoveRange(suKiens);
        _db.ManhMois.RemoveRange(manhMois);
        _db.NhanVats.RemoveRange(nhanVats);
        _db.DiaDiems.RemoveRange(diaDiems);
        _db.VuAns.Remove(vuAn);
    }

    // ===================== Nhân vật =====================

    public Task<NhanVat?> LayNhanVatAsync(int maNhanVat, CancellationToken ct = default)
        => _db.NhanVats
            .Include(n => n.VuAn)
            .FirstOrDefaultAsync(n => n.MaNhanVat == maNhanVat, ct);

    public Task<List<NhanVat>> LayNhanVatTheoVuAnAsync(int maVuAn, CancellationToken ct = default)
        => _db.NhanVats
            .Where(n => n.MaVuAn == maVuAn)
            .OrderBy(n => n.MaNhanVat)
            .ToListAsync(ct);

    // ===================== Địa điểm =====================

    public Task<DiaDiem?> LayDiaDiemAsync(int maDiaDiem, CancellationToken ct = default)
        => _db.DiaDiems.FirstOrDefaultAsync(d => d.MaDiaDiem == maDiaDiem, ct);

    public Task<List<DiaDiem>> LayDiaDiemTheoVuAnAsync(int maVuAn, CancellationToken ct = default)
        => _db.DiaDiems
            .Where(d => d.MaVuAn == maVuAn)
            .OrderBy(d => d.MaDiaDiem)
            .ToListAsync(ct);

    // ===================== Manh mối =====================

    public Task<ManhMoi?> LayManhMoiAsync(int maManhMoi, CancellationToken ct = default)
        => _db.ManhMois
            .Include(m => m.DiaDiem)
            .Include(m => m.NhanVatNguon)
            .FirstOrDefaultAsync(m => m.MaManhMoi == maManhMoi, ct);

    public Task<List<ManhMoi>> LayManhMoiTheoVuAnAsync(int maVuAn, CancellationToken ct = default)
        => _db.ManhMois
            .Include(m => m.DiaDiem)
            .Include(m => m.NhanVatNguon)
            .Where(m => m.MaVuAn == maVuAn)
            .OrderBy(m => m.MaManhMoi)
            .ToListAsync(ct);

    public Task<List<ManhMoi>> LayManhMoiTheoDiaDiemAsync(int maDiaDiem, CancellationToken ct = default)
        => _db.ManhMois
            .Where(m => m.MaDiaDiem == maDiaDiem)
            .OrderBy(m => m.MaManhMoi)
            .ToListAsync(ct);

    public Task<List<ManhMoi>> LayManhMoiTheoNguonNhanVatAsync(int maNhanVat, CancellationToken ct = default)
        => _db.ManhMois
            .Where(m => m.MaNhanVatNguon == maNhanVat)
            .OrderBy(m => m.MaManhMoi)
            .ToListAsync(ct);

    // ===================== Bí mật =====================

    public Task<BiMat?> LayBiMatAsync(int maBiMat, CancellationToken ct = default)
        => _db.BiMats.FirstOrDefaultAsync(b => b.MaBiMat == maBiMat, ct);

    public Task<List<BiMat>> LayBiMatTheoNhanVatAsync(int maNhanVat, CancellationToken ct = default)
        => _db.BiMats
            .Where(b => b.MaNhanVat == maNhanVat)
            .OrderBy(b => b.MaBiMat)
            .ToListAsync(ct);

    // ===================== Ký ức =====================

    public Task<KyUc?> LayKyUcAsync(int maKyUc, CancellationToken ct = default)
        => _db.KyUcs.FirstOrDefaultAsync(k => k.MaKyUc == maKyUc, ct);

    public Task<List<KyUc>> LayKyUcTheoNhanVatAsync(int maNhanVat, CancellationToken ct = default)
        => _db.KyUcs
            .Where(k => k.MaNhanVat == maNhanVat)
            .OrderBy(k => k.MaKyUc)
            .ToListAsync(ct);

    // ===================== Dòng thời gian =====================

    public Task<DongThoiGian?> LaySuKienAsync(int maSuKien, CancellationToken ct = default)
        => _db.DongThoiGians.FirstOrDefaultAsync(d => d.MaSuKien == maSuKien, ct);

    public Task<List<DongThoiGian>> LayDongThoiGianAsync(int maVuAn, bool? laSuThat = null, CancellationToken ct = default)
    {
        var truyVan = _db.DongThoiGians
            .Include(d => d.NhanVat)
            .Include(d => d.DiaDiem)
            .Where(d => d.MaVuAn == maVuAn);

        if (laSuThat is bool suThat)
            truyVan = truyVan.Where(d => d.LaSuThat == suThat);

        return truyVan
            .OrderBy(d => d.ThoiDiem)
            .ThenBy(d => d.MaSuKien)
            .ToListAsync(ct);
    }

    // ===================== Kiểm tra tham chiếu =====================

    public async Task<bool> ManhMoiDangDuocDungAsync(int maManhMoi, CancellationToken ct = default)
        => await _db.BiMats.AnyAsync(b => b.MaManhMoiMoKhoa == maManhMoi, ct)
           || await _db.KyUcs.AnyAsync(k => k.MaManhMoiDieuKien == maManhMoi, ct)
           || await _db.TinNhans.AnyAsync(t => t.MaManhMoiDinhKem == maManhMoi, ct)
           || await _db.ManhMoiDaThus.AnyAsync(m => m.MaManhMoi == maManhMoi, ct);

    public async Task GoManhMoiKhoiLuotChoiAsync(int maManhMoi, int maTaiKhoan, CancellationToken ct = default)
    {
        var maLuot = _db.LuotChois.Where(l => l.MaTaiKhoan == maTaiKhoan).Select(l => l.MaLuotChoi);
        var maPhien = _db.PhienThamVans.Where(p => maLuot.Contains(p.MaLuotChoi)).Select(p => p.MaPhien);

        await _db.ManhMoiDaThus.Where(m => m.MaManhMoi == maManhMoi && maLuot.Contains(m.MaLuotChoi))
            .ExecuteDeleteAsync(ct);
        await _db.TinNhans.Where(t => t.MaManhMoiDinhKem == maManhMoi && maPhien.Contains(t.MaPhien))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.MaManhMoiDinhKem, (int?)null), ct);
    }
}
