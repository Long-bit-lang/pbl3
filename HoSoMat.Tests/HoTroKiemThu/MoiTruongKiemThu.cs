using HoSoMat.BLL.Services;
using HoSoMat.BLL.Validators;
using HoSoMat.DTO;
using Microsoft.EntityFrameworkCore;

namespace HoSoMat.Tests.HoTroKiemThu;

/// <summary>Một CSDL mẫu riêng + toàn bộ service BLL thật + tác nhân AI giả.</summary>
public sealed class MoiTruongKiemThu : IDisposable
{
    public MoiTruongKiemThu()
    {
        NhatKy = new NhatKyAgentService(Csdl.UowFactory);
        DieuTra = new DieuTraService(Csdl.UowFactory);
        Auth = new AuthService(Csdl.UowFactory, Phien, GioiHanDangNhap, GioiHanDoiEmail);
        Admin = new AdminService(Csdl.UowFactory, Phien, KetNoi, GioiHanDangNhap);
        Game = new GameService(Csdl.UowFactory, Phien, DieuTra, NhatKy, Npc, TroLy, ThamPhan, GioiHanAI);
        VuAn = new CaseService(Csdl.UowFactory, Phien, new CaseValidator());
        BanNhap = new DraftService(Csdl.UowFactory, Phien, new CaseValidator(), BienKich, NhatKy, GioiHanAI);
    }

    public CsdlKiemThu Csdl { get; } = CsdlKiemThu.CoDuLieuMau();
    public MaMau Ma => CsdlKiemThu.Ma;
    public PhienLamViec Phien { get; } = new();
    public GioiHanYeuCauAI GioiHanAI { get; } = new();
    public GioiHanDangNhap GioiHanDangNhap { get; } = new();
    public GioiHanDoiEmail GioiHanDoiEmail { get; } = new();

    public NpcAgentGia Npc { get; } = new();
    public TroLyAgentGia TroLy { get; } = new();
    public ThamPhanAgentGia ThamPhan { get; } = new();
    public BienKichAgentGia BienKich { get; } = new();
    public KiemTraKetNoiGia KetNoi { get; } = new();

    public NhatKyAgentService NhatKy { get; }
    public DieuTraService DieuTra { get; }
    public AuthService Auth { get; }
    public AdminService Admin { get; }
    public GameService Game { get; }
    public CaseService VuAn { get; }
    public DraftService BanNhap { get; }

    /// <summary>Đặt phiên làm việc cho một tài khoản có sẵn (không qua BCrypt).</summary>
    public TaiKhoanDTO DangNhapLam(string tenDangNhap)
    {
        using var db = Csdl.TaoDb();
        var tk = db.TaiKhoans.Include(t => t.VaiTro).Single(t => t.TenDangNhap == tenDangNhap);
        var dto = new TaiKhoanDTO
        {
            MaTaiKhoan = tk.MaTaiKhoan,
            TenDangNhap = tk.TenDangNhap,
            HoTen = tk.HoTen,
            Email = tk.Email,
            MaVaiTro = tk.MaVaiTro,
            TenVaiTro = tk.VaiTro.TenVaiTro,
            TrangThai = tk.TrangThai,
            DauPhien = AuthService.TinhDauPhien(tk)
        };
        Phien.DatNguoiDung(dto);
        return dto;
    }

    public TaiKhoanDTO LaNguoiChoi() => DangNhapLam("nguoichoi");
    public TaiKhoanDTO LaBienKich() => DangNhapLam("bienkich");
    public TaiKhoanDTO LaQuanTri() => DangNhapLam("quantri");

    /// <summary>Đăng nhập người chơi mẫu và bắt đầu vụ án mẫu; trả về mã lượt chơi.</summary>
    public async Task<int> BatDauVuAnMauAsync()
    {
        LaNguoiChoi();
        return (await Game.BatDauHoacTiepTucAsync(Ma.VuAn)).MaLuotChoi;
    }

    public void TatAI(string loaiAgent)
        => Csdl.Sua(db => db.CauHinhAIs.Single(c => c.LoaiAgent == loaiAgent).BatAI = false);

    public void DatHanMuc(string loaiAgent, int soLuot)
        => Csdl.Sua(db => db.CauHinhAIs.Single(c => c.LoaiAgent == loaiAgent).SoLuotToiDaMoiNgay = soLuot);

    public void Dispose() => Csdl.Dispose();
}
