using System.Data.Common;
using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.DAL;
using HoSoMat.DAL.Seed;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HoSoMat.Tests.TangNghiepVu;

public sealed class AdminServiceTests : IDisposable
{
    private const string NguonBiKhoa = "198.51.100.7";
    private readonly MoiTruongKiemThu _mt = new();
    private MaMau Ma => _mt.Ma;

    public void Dispose() => _mt.Dispose();

    private static CauHinhAIDTO CauHinh(Action<CauHinhAIDTO>? sua = null)
    {
        var dto = new CauHinhAIDTO
        {
            LoaiAgent = LoaiAgent.NPC,
            NhaCungCap = NhaCungCapAI.Ollama,
            Model = "qwen3:8b",
            MaxTokens = 1024,
            SoLuotToiDaMoiNgay = 10,
            ThoiGianChoGiay = 60,
            BatAI = true
        };
        sua?.Invoke(dto);
        return dto;
    }

    private static TaoTaiKhoanDTO CuaSau() => new()
    {
        TenDangNhap = "cua_sau", MatKhau = "MatKhau@123", HoTen = "Cửa sau", TenVaiTro = VaiTroTen.QuanTri
    };

    // ---------- Phân quyền ----------

    [Theory]
    [InlineData(null)]
    [InlineData("nguoichoi")]
    [InlineData("bienkich")]
    public async Task PhanQuyen_KhongPhaiQuanTri_MoiChucNangDeuTuChoi(string? tenDangNhap)
    {
        if (tenDangNhap is not null) _mt.DangNhapLam(tenDangNhap);
        var admin = _mt.Admin;
        var cacThaoTac = new Func<Task>[]
        {
            () => admin.TimTaiKhoanAsync(null, null),
            () => admin.TaoTaiKhoanAsync(new TaoTaiKhoanDTO()),
            () => admin.KhoaTaiKhoanAsync(Ma.NguoiChoi),
            () => admin.MoKhoaTaiKhoanAsync(Ma.NguoiChoi),
            () => admin.DatLaiMatKhauAsync(Ma.QuanTri, "Moi@12345"),
            () => admin.DoiVaiTroAsync(Ma.NguoiChoi, VaiTroTen.QuanTri),
            () => admin.LayVaiTroAsync(),
            () => admin.LayCauHinhAIAsync(),
            () => admin.CapNhatCauHinhAIAsync(CauHinh()),
            () => admin.KiemTraKetNoiAsync("Ollama", "qwen3:8b"),
            () => admin.LayNhatKyAsync(null),
            () => admin.ThongKeTheoNgayAsync(DateTime.Today, DateTime.Today)
        };

        foreach (var thaoTac in cacThaoTac)
            await Assert.ThrowsAsync<KhongDuQuyenException>(thaoTac);

        Assert.Empty(_mt.KetNoi.CacLanGoi);
        Assert.All(_mt.Csdl.Doc(db => db.TaiKhoans.ToList()), t => Assert.True(t.TrangThai));
    }

    // ---------- Tài khoản ----------

    [Fact]
    public async Task TaoTaiKhoan_VaiTroBatKy_TimDuoc_TrungTenBaoLoi()
    {
        _mt.LaQuanTri();
        var dto = new TaoTaiKhoanDTO
        {
            TenDangNhap = "bk2",
            MatKhau = "MatKhau@123",
            HoTen = "Biên kịch 2",
            TenVaiTro = "bienkich"
        };

        var tk = await _mt.Admin.TaoTaiKhoanAsync(dto);

        Assert.Equal(VaiTroTen.BienKich, tk.TenVaiTro);
        Assert.Equal(2, (await _mt.Admin.TimTaiKhoanAsync(null, "BienKich")).Count);
        Assert.Equal("bk2", Assert.Single(await _mt.Admin.TimTaiKhoanAsync("BK2", null)).TenDangNhap);
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Admin.TaoTaiKhoanAsync(dto));
        Assert.Equal(3, (await _mt.Admin.LayVaiTroAsync()).Count);
    }

    [Fact]
    public async Task KhoaVaMoKhoa_MoKhoaXoaLuonKhoaTam()
    {
        _mt.LaQuanTri();

        Assert.False((await _mt.Admin.KhoaTaiKhoanAsync(Ma.NguoiChoi)).TrangThai);
        Assert.False((await _mt.Admin.KhoaTaiKhoanAsync(Ma.NguoiChoi)).TrangThai);   // khóa lại: không đổi
        _mt.Csdl.Sua(db =>
        {
            var t = db.TaiKhoans.Single(x => x.MaTaiKhoan == Ma.NguoiChoi);
            t.KhoaDen = DateTime.Now.AddMinutes(10);
            t.SoLanSaiMatKhau = 4;
        });
        for (var i = 0; i < LuatChoi.SoLanSaiMatKhauToiDa; i++)
            _mt.GioiHanDangNhap.GhiNhanLanThu(Ma.NguoiChoi, NguonBiKhoa, DateTime.Now, out _);
        var mo = await _mt.Admin.MoKhoaTaiKhoanAsync(Ma.NguoiChoi);

        Assert.True(mo.TrangThai);
        Assert.Null(mo.KhoaDen);
        Assert.Equal(0, mo.SoLanSaiMatKhau);
        Assert.False(_mt.GioiHanDangNhap.DangKhoa(Ma.NguoiChoi, NguonBiKhoa, DateTime.Now));   // cả khóa theo nguồn
    }

    [Fact]
    public async Task KhongTuKhoa_TuMoKhoa_TuDatLaiMatKhau_HayTuHaQuyen()
    {
        _mt.LaQuanTri();
        var truoc = _mt.Csdl.Doc(AnhChup);

        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Admin.KhoaTaiKhoanAsync(Ma.QuanTri));
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Admin.MoKhoaTaiKhoanAsync(Ma.QuanTri));
        var tuDatLai = await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.Admin.DatLaiMatKhauAsync(Ma.QuanTri, "MatKhauMoi@1"));
        Assert.Contains("Đổi mật khẩu", tuDatLai.Message);
        Assert.Equal(truoc, _mt.Csdl.Doc(AnhChup));
        await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.Admin.DoiVaiTroAsync(Ma.QuanTri, VaiTroTen.NguoiChoi));
        Assert.Equal(VaiTroTen.QuanTri, (await _mt.Admin.DoiVaiTroAsync(Ma.QuanTri, "quantri")).TenVaiTro);
    }

    [Fact]
    public async Task PhienCuQuanTriBiKhoa_KhongKhoaHayHaQuyenQuanTriConLai()
    {
        var quanTri2 = _mt.Csdl.ThemTaiKhoan("quantri2", VaiTroTen.QuanTri);
        _mt.LaQuanTri();
        Assert.False((await _mt.Admin.KhoaTaiKhoanAsync(quanTri2)).TrangThai);   // còn 2 quản trị viên: khóa được
        // quantri2 bị quantri khóa nhưng phiên vẫn còn: quantri là quản trị viên hoạt động duy nhất. Người bấm bị xét
        // lại trong CSDL trước cả quy tắc "quản trị viên cuối cùng".
        _mt.DangNhapLam("quantri2");

        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Admin.KhoaTaiKhoanAsync(Ma.QuanTri));
        await Assert.ThrowsAsync<KhongDuQuyenException>(
            () => _mt.Admin.DoiVaiTroAsync(Ma.QuanTri, VaiTroTen.BienKich));
        var quanTri = _mt.Csdl.Doc(db => db.TaiKhoans.Where(t => t.MaTaiKhoan == Ma.QuanTri)
            .Select(t => new { t.TrangThai, t.VaiTro.TenVaiTro }).Single());
        Assert.Equal((true, VaiTroTen.QuanTri), (quanTri.TrangThai, quanTri.TenVaiTro));
    }

    [Theory]
    [InlineData("Khoa")]
    [InlineData("HaQuyen")]
    [InlineData("DatLaiMatKhau")]
    public async Task QuanTriBiThuHoi_PhienCu_KhongGhiDuocGi(string cach)
    {
        var quanTri2 = _mt.Csdl.ThemTaiKhoan("quantri2", VaiTroTen.QuanTri);
        _mt.Csdl.ThemTaiKhoan("quantri3", VaiTroTen.QuanTri);   // còn quản trị viên khác: luật "cuối cùng" không chặn
        var biKhoa = _mt.Csdl.ThemTaiKhoan("bi_khoa", trangThai: false);
        // Mạch của quantri2 mở trước khi bị thu hồi và chưa tới lần kiểm tra lại phiên: vẫn giữ phiên cũ.
        var phienCu = _mt.DangNhapLam("quantri2");
        _mt.LaQuanTri();
        await (cach switch
        {
            "Khoa" => _mt.Admin.KhoaTaiKhoanAsync(quanTri2),
            "HaQuyen" => _mt.Admin.DoiVaiTroAsync(quanTri2, VaiTroTen.NguoiChoi),
            _ => _mt.Admin.DatLaiMatKhauAsync(quanTri2, "MatKhauMoi@1")
        });
        var truoc = _mt.Csdl.Doc(AnhChup);
        _mt.Phien.DatNguoiDung(phienCu);

        var cacThaoTac = new Func<Task>[]
        {
            () => _mt.Admin.TaoTaiKhoanAsync(CuaSau()),
            () => _mt.Admin.DoiVaiTroAsync(Ma.NguoiChoi, VaiTroTen.QuanTri),
            () => _mt.Admin.DoiVaiTroAsync(quanTri2, VaiTroTen.QuanTri),   // tự nâng quyền lại
            () => _mt.Admin.KhoaTaiKhoanAsync(Ma.QuanTri),
            () => _mt.Admin.MoKhoaTaiKhoanAsync(biKhoa),
            () => _mt.Admin.DatLaiMatKhauAsync(Ma.QuanTri, "MatKhau@456"),
            () => _mt.Admin.CapNhatCauHinhAIAsync(CauHinh(c => c.Model = "cua-sau:1b"))
        };
        foreach (var thaoTac in cacThaoTac)
            await Assert.ThrowsAsync<KhongDuQuyenException>(thaoTac);
        var tuMoKhoa = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Admin.MoKhoaTaiKhoanAsync(quanTri2));

        Assert.Contains("tự mở khóa", tuMoKhoa.Message);
        Assert.Equal(truoc, _mt.Csdl.Doc(AnhChup));
    }

    [Fact]
    public async Task PhienCuSauDatLaiMatKhau_LuuHoSo_KhongLamMoiDauPhien()
    {
        var quanTri2 = _mt.Csdl.ThemTaiKhoan("quantri2", VaiTroTen.QuanTri);
        var phienCu = _mt.DangNhapLam("quantri2");
        _mt.LaQuanTri();
        await _mt.Admin.DatLaiMatKhauAsync(quanTri2, "MatKhauMoi@1");
        _mt.Phien.DatNguoiDung(phienCu);

        var hoSo = await _mt.Auth.CapNhatHoSoAsync("Quản trị hai", null);

        Assert.Equal((phienCu.DauPhien, phienCu.DauPhien), (hoSo.DauPhien, _mt.Phien.NguoiDung!.DauPhien));
        await Assert.ThrowsAsync<KhongDuQuyenException>(
            () => _mt.Admin.DoiVaiTroAsync(Ma.NguoiChoi, VaiTroTen.QuanTri));
    }

    [Fact]
    public async Task PhienCuLuuHoSo_ChiNhanHoTen_KhongNhanVaiTroMoi()
    {
        // Mạch của nguoichoi mở trước khi được nâng quyền. Nếu lưu hồ sơ đưa vai trò mới vào phiên cũ thì khi bị hạ
        // lại, dấu phiên cũ khớp CSDL trở lại và phiên lệch đó qua được YeuCauVaiTro(QuanTri).
        var phienCu = _mt.DangNhapLam("nguoichoi");
        string dauPhienCu = phienCu.DauPhien;
        _mt.LaQuanTri();
        await _mt.Admin.DoiVaiTroAsync(Ma.NguoiChoi, VaiTroTen.QuanTri);
        _mt.Phien.DatNguoiDung(phienCu);

        var hoSo = await _mt.Auth.CapNhatHoSoAsync("Người chơi mới", null);

        Assert.Same(hoSo, _mt.Phien.NguoiDung);
        Assert.Equal(("Người chơi mới", VaiTroTen.NguoiChoi, dauPhienCu), (hoSo.HoTen, hoSo.TenVaiTro, hoSo.DauPhien));
        Assert.Equal("Người chơi mới",
            _mt.Csdl.Doc(db => db.TaiKhoans.Single(t => t.MaTaiKhoan == Ma.NguoiChoi).HoTen));
        _mt.LaQuanTri();
        await _mt.Admin.DoiVaiTroAsync(Ma.NguoiChoi, VaiTroTen.NguoiChoi);
        _mt.Phien.DatNguoiDung(hoSo);
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Admin.TimTaiKhoanAsync(null, null));
        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Admin.TaoTaiKhoanAsync(CuaSau()));
    }

    [Fact]
    public async Task PhienLech_VaiTroQuanTriMaCsdlKhongPhai_BiTuChoi()
    {
        // Phiên ghi vai trò QuanTri cùng dấu phiên của dòng NguoiChoi: vai trò phải xét theo CSDL.
        _mt.DangNhapLam("nguoichoi").TenVaiTro = VaiTroTen.QuanTri;
        var truoc = _mt.Csdl.Doc(AnhChup);

        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Admin.TaoTaiKhoanAsync(CuaSau()));
        await Assert.ThrowsAsync<KhongDuQuyenException>(
            () => _mt.Admin.DoiVaiTroAsync(Ma.NguoiChoi, VaiTroTen.QuanTri));
        Assert.Equal(truoc, _mt.Csdl.Doc(AnhChup));
    }

    [Fact]
    public async Task PhienTuAuthService_GhiQuanTriDuoc()
    {
        // Phiên dựng bằng các đường thật của AuthService (không qua DangNhapLam) không bị xét lại nhầm.
        var tk = await _mt.Auth.DangNhapAsync(DuLieuMau.TenDangNhapQuanTri, DuLieuMau.MatKhauQuanTri);
        await _mt.Admin.TaoTaiKhoanAsync(CuaSau());
        _mt.Auth.DangXuat();
        await _mt.Auth.KhoiPhucPhienAsync(tk.MaTaiKhoan, tk.DauPhien);
        await _mt.Admin.KhoaTaiKhoanAsync(Ma.NguoiChoi);
        await _mt.Auth.CapNhatHoSoAsync("Quản trị mới", "qt@hosomat.vn");
        await _mt.Admin.MoKhoaTaiKhoanAsync(Ma.NguoiChoi);
        await _mt.Auth.DoiMatKhauAsync(DuLieuMau.MatKhauQuanTri, "MatKhauMoi@9", "MatKhauMoi@9");
        await _mt.Admin.DoiVaiTroAsync(Ma.NguoiChoi, VaiTroTen.BienKich);

        var nguoiChoi = _mt.Csdl.Doc(db => db.TaiKhoans.Where(t => t.MaTaiKhoan == Ma.NguoiChoi)
            .Select(t => new { t.TrangThai, t.VaiTro.TenVaiTro }).Single());
        Assert.Equal((true, VaiTroTen.BienKich), (nguoiChoi.TrangThai, nguoiChoi.TenVaiTro));
    }

    // Mọi cột mà thao tác quản trị có thể ghi, gộp thành chuỗi để so trước/sau.
    private static string AnhChup(HoSoMatDbContext db) => string.Join("\n",
        db.TaiKhoans.OrderBy(t => t.MaTaiKhoan).AsEnumerable()
            .Select(t => $"{t.MaTaiKhoan}|{t.TenDangNhap}|{t.MaVaiTro}|{t.TrangThai}|{t.MatKhauHash}|{t.KhoaDen}")
            .Concat(db.CauHinhAIs.OrderBy(c => c.LoaiAgent).AsEnumerable().Select(c => $"{c.LoaiAgent}|{c.Model}")));

    [Theory]
    [InlineData("Khoa")]
    [InlineData("DoiVaiTro")]
    public async Task KhoaHoacDoiVaiTro_GiuQuanTriVienDenKhiXacNhan(string thaoTac)
    {
        var quanTri2 = _mt.Csdl.ThemTaiKhoan("quantri2", VaiTroTen.QuanTri);
        var ghi = new GhiLaiLenh();
        var admin = new AdminService(_mt.Csdl.TaoUowFactory(ghi), _mt.Phien, _mt.KetNoi, _mt.GioiHanDangNhap);
        _mt.LaQuanTri();

        await (thaoTac == "Khoa"
            ? admin.KhoaTaiKhoanAsync(quanTri2)
            : admin.DoiVaiTroAsync(quanTri2, VaiTroTen.NguoiChoi));

        // Lệnh đầu tiên giữ mọi quản trị viên đang hoạt động, lệnh ghi tài khoản đích chạy trong CÙNG giao dịch: quản
        // trị viên khác khóa hay hạ quyền cùng lúc phải chờ giao dịch này xác nhận rồi mới đếm.
        var capNhat = ghi.CacLenh.Where(l => l.Sql.StartsWith("UPDATE", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, capNhat.Count);
        Assert.StartsWith("UPDATE", ghi.CacLenh[0].Sql);
        Assert.NotNull(capNhat[0].GiaoDich);
        Assert.Same(capNhat[0].GiaoDich, capNhat[1].GiaoDich);
    }

    [Fact]
    public async Task DoiVaiTro_NguoiKhac_ThanhCong_VaiTroLa_BaoLoi()
    {
        _mt.LaQuanTri();

        Assert.Equal(VaiTroTen.BienKich, (await _mt.Admin.DoiVaiTroAsync(Ma.NguoiChoi, "BienKich")).TenVaiTro);
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Admin.DoiVaiTroAsync(Ma.NguoiChoi, "Sep"));
        await Assert.ThrowsAsync<KhongTimThayException>(() => _mt.Admin.DoiVaiTroAsync(999, "BienKich"));
    }

    [Fact]
    public async Task DatLaiMatKhau_GoKhoaTam_GiuKhoaCuaQuanTri()
    {
        var ma = _mt.Csdl.ThemTaiKhoan("quen_mk", trangThai: false);
        _mt.Csdl.Sua(db => db.TaiKhoans.Single(t => t.MaTaiKhoan == ma).KhoaDen = DateTime.Now.AddMinutes(9));
        _mt.LaQuanTri();

        var tk = await _mt.Admin.DatLaiMatKhauAsync(ma, "Moi@12345");

        Assert.Null(tk.KhoaDen);
        Assert.False(tk.TrangThai);
        Assert.True(BCrypt.Net.BCrypt.Verify("Moi@12345",
            _mt.Csdl.Doc(db => db.TaiKhoans.Single(t => t.MaTaiKhoan == ma)).MatKhauHash));
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Admin.DatLaiMatKhauAsync(ma, "123"));
    }

    [Fact]
    public async Task DatLaiMatKhau_NguonDangBiKhoaTam_DangNhapDuocNgay()
    {
        // Bản web: 5 lần sai từ một nguồn khóa nguồn đó với tài khoản (trong bộ nhớ, không ghi cột KhoaDen).
        var bayGio = DateTime.Now;
        for (var i = 0; i < LuatChoi.SoLanSaiMatKhauToiDa; i++)
        {
            _mt.GioiHanDangNhap.GhiNhanLanThu(Ma.NguoiChoi, NguonBiKhoa, bayGio, out _);
            _mt.GioiHanDangNhap.GhiNhanLanThu(Ma.BienKich, NguonBiKhoa, bayGio, out _);
        }
        _mt.LaQuanTri();

        await _mt.Admin.DatLaiMatKhauAsync(Ma.NguoiChoi, "MatKhauMoi@1");

        Assert.False(_mt.GioiHanDangNhap.DangKhoa(Ma.NguoiChoi, NguonBiKhoa, DateTime.Now));
        Assert.True(_mt.GioiHanDangNhap.DangKhoa(Ma.BienKich, NguonBiKhoa, DateTime.Now));   // tài khoản khác giữ khóa
        var tk = await _mt.Auth.DangNhapAsync("nguoichoi", "MatKhauMoi@1", NguonBiKhoa);
        Assert.Equal(Ma.NguoiChoi, tk.MaTaiKhoan);
    }

    // ---------- Cấu hình AI ----------

    [Fact]
    public async Task LayCauHinhAI_LuonDu4Loai_LoaiThieuLayMacDinh_CapNhatTaoDongMoi()
    {
        _mt.LaQuanTri();
        _mt.Csdl.ChayLenh("DELETE FROM CauHinhAI WHERE LoaiAgent = 'TroLy'");

        var ds = await _mt.Admin.LayCauHinhAIAsync();
        var moi = await _mt.Admin.CapNhatCauHinhAIAsync(CauHinh(c => c.LoaiAgent = "troly"));

        Assert.Equal(LoaiAgent.TatCa, ds.Select(c => c.LoaiAgent));
        Assert.Equal(0, ds[1].MaCauHinh);
        Assert.True(moi.MaCauHinh > 0);
        Assert.Equal(4, _mt.Csdl.Doc(db => db.CauHinhAIs.Count()));
    }

    [Theory]
    [InlineData(64, 0, 5)]
    [InlineData(128_000, 100_000, 600)]
    public async Task CapNhatCauHinhAI_GiaTriBien_ChapNhan(int maxTokens, int soLuot, int thoiGianCho)
    {
        _mt.LaQuanTri();

        var kq = await _mt.Admin.CapNhatCauHinhAIAsync(CauHinh(c =>
        {
            c.NhaCungCap = "claude";
            c.Model = " claude-haiku-5-5 ";
            c.MaxTokens = maxTokens;
            c.SoLuotToiDaMoiNgay = soLuot;
            c.ThoiGianChoGiay = thoiGianCho;
            c.BatAI = false;
        }));

        var dong = _mt.Csdl.Doc(db => db.CauHinhAIs.Single(c => c.LoaiAgent == LoaiAgent.NPC));
        Assert.Equal((NhaCungCapAI.Claude, "claude-haiku-5-5", maxTokens, soLuot, thoiGianCho, false),
            (dong.NhaCungCap, dong.Model, dong.MaxTokens, dong.SoLuotToiDaMoiNgay, dong.ThoiGianChoGiay, dong.BatAI));
        Assert.Equal(dong.MaCauHinh, kq.MaCauHinh);
    }

    [Theory]
    [InlineData("MaxTokens63")]
    [InlineData("MaxTokens128001")]
    [InlineData("ThoiGian4")]
    [InlineData("ThoiGian601")]
    [InlineData("SoLuotAm")]
    [InlineData("NhaCungCapSai")]
    [InlineData("LoaiAgentSai")]
    [InlineData("ModelRong")]
    [InlineData("ModelDai51")]
    [InlineData("ModelCoKhoangTrang")]
    public async Task CapNhatCauHinhAI_GiaTriSai_BaoLoi(string truongHop)
    {
        _mt.LaQuanTri();
        var dto = CauHinh(c =>
        {
            switch (truongHop)
            {
                case "MaxTokens63": c.MaxTokens = 63; break;
                case "MaxTokens128001": c.MaxTokens = 128_001; break;
                case "ThoiGian4": c.ThoiGianChoGiay = 4; break;
                case "ThoiGian601": c.ThoiGianChoGiay = 601; break;
                case "SoLuotAm": c.SoLuotToiDaMoiNgay = -1; break;
                case "NhaCungCapSai": c.NhaCungCap = "OpenAI"; break;
                case "LoaiAgentSai": c.LoaiAgent = "Khac"; break;
                case "ModelRong": c.Model = "  "; break;
                case "ModelDai51": c.Model = new string('a', 51); break;
                case "ModelCoKhoangTrang": c.Model = "qwen 3"; break;
            }
        });

        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Admin.CapNhatCauHinhAIAsync(dto));

        Assert.Equal(1024, _mt.Csdl.Doc(db => db.CauHinhAIs.Single(c => c.LoaiAgent == LoaiAgent.NPC)).MaxTokens);
    }

    [Fact]
    public async Task KiemTraKetNoi_TruyenTenChuan_NgoaiLeThanhKetQuaThatBai()
    {
        _mt.LaQuanTri();

        Assert.True((await _mt.Admin.KiemTraKetNoiAsync("ollama", " qwen3:8b ")).ThanhCong);
        _mt.KetNoi.Loi = new HttpRequestException("từ chối kết nối");
        var loi = await _mt.Admin.KiemTraKetNoiAsync("CLAUDE", "claude-opus-5-5");

        Assert.Equal(("Ollama", "qwen3:8b"), _mt.KetNoi.CacLanGoi[0]);
        Assert.False(loi.ThanhCong);
        Assert.Contains("từ chối kết nối", loi.ThongDiep);
    }

    // ---------- Nhật ký, thống kê ----------

    [Fact]
    public async Task LayNhatKy_MoiNhatTruoc_KemTenDangNhap_NgayNguocBaoLoi()
    {
        _mt.Csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.NPC, thoiDiem: DateTime.Today.AddDays(-1));
        _mt.Csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.TroLy);
        _mt.LaQuanTri();
        var boLoc = new BoLocAgentLogDTO { DenNgay = DateTime.Today, SoDongToiDa = -1, LoaiAgent = "npc" };

        var ds = await _mt.Admin.LayNhatKyAsync(null);
        var npc = await _mt.Admin.LayNhatKyAsync(boLoc);

        Assert.Equal(new[] { LoaiAgent.TroLy, LoaiAgent.NPC }, ds.Select(d => d.LoaiAgent));
        Assert.Equal("nguoichoi", ds[0].TenDangNhap);
        Assert.Single(npc);
        Assert.Equal(-1, boLoc.SoDongToiDa);   // không sửa đối tượng của giao diện
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Admin.LayNhatKyAsync(
            new BoLocAgentLogDTO { TuNgay = DateTime.Today, DenNgay = DateTime.Today.AddDays(-1) }));
    }

    [Fact]
    public async Task ThongKeTheoNgay_DienNgayTrong_GioiHan366Ngay()
    {
        _mt.Csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.NPC, 2);
        _mt.LaQuanTri();
        var homNay = DateTime.Today;

        var ds = await _mt.Admin.ThongKeTheoNgayAsync(homNay.AddDays(-2).AddHours(5), homNay);

        Assert.Equal(new[] { 0, 0, 2 }, ds.Select(d => d.SoLuotGoiMoHinh));
        Assert.Equal(366, (await _mt.Admin.ThongKeTheoNgayAsync(homNay.AddDays(-365), homNay)).Count);
        await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.Admin.ThongKeTheoNgayAsync(homNay.AddDays(-366), homNay));
        await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.Admin.ThongKeTheoNgayAsync(homNay, homNay.AddDays(-1)));
    }

    /// <summary>Ghi lại câu SQL và giao dịch (null: tự xác nhận) của mọi lệnh EF gửi xuống CSDL.</summary>
    private sealed class GhiLaiLenh : DbCommandInterceptor
    {
        public List<(string Sql, DbTransaction? GiaoDich)> CacLenh { get; } = [];

        public override DbCommand CommandInitialized(CommandEndEventData eventData, DbCommand result)
        {
            CacLenh.Add((result.CommandText, result.Transaction));
            return result;
        }
    }
}
