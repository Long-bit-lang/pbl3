using HoSoMat.BLL.Validators;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;

namespace HoSoMat.Tests.TangNghiepVu;

public class CaseValidatorTests
{
    private readonly CaseValidator _validator = new();

    private KetQuaKiemTraDTO KiemTra(Action<VuAnNhapDTO> sua)
    {
        var vuAn = VuAnNhapMau.HopLe();
        sua(vuAn);
        return _validator.KiemTra(vuAn);
    }

    [Fact]
    public void BanNhapMau_HopLe_KhongLoiKhongCanhBao()
    {
        var kq = _validator.KiemTra(VuAnNhapMau.HopLe());

        Assert.True(kq.HopLe, string.Join("; ", kq.Loi));
        Assert.Empty(kq.CanhBao);
    }

    [Fact]
    public async Task VuAnMauTrongCsdl_HopLe()
    {
        using var csdl = CsdlKiemThu.CoDuLieuMau();
        await using var uow = csdl.UowFactory.Tao();
        var vuAn = await uow.VuAn.LayDayDuAsync(CsdlKiemThu.Ma.VuAn);

        var kq = _validator.KiemTra(VuAnNhapMapper.SangVuAnNhap(vuAn!));

        Assert.True(kq.HopLe, string.Join("; ", kq.Loi));
    }

    [Theory]
    [InlineData("HaiHungThu", "đúng một hung thủ")]
    [InlineData("KhongHungThu", "đúng một hung thủ")]
    [InlineData("HaiNanNhan", "đúng một nạn nhân")]
    [InlineData("KhongNanNhan", "đúng một nạn nhân")]
    [InlineData("HungThuLaNanNhan", "không được đồng thời là nạn nhân")]
    [InlineData("MotManhMoiBatBuoc", "ít nhất 2 manh mối bắt buộc")]
    [InlineData("ManhMoiKhongNguon", "chưa có nguồn")]
    [InlineData("ManhMoiDiaDiemLa", "địa điểm \"DD9\" không tồn tại")]
    [InlineData("ManhMoiNguonLa", "nhân vật nguồn \"NV9\" không tồn tại")]
    [InlineData("ManhMoiNguonNanNhan", "nguồn là nạn nhân")]
    [InlineData("LoaiManhMoiSai", "không hợp lệ")]
    [InlineData("BiMatMuc3KhongMoKhoa", "bắt buộc phải có manh mối mở khóa")]
    [InlineData("BiMatMoKhoaLa", "manh mối mở khóa \"MM9\" không tồn tại")]
    [InlineData("BiMatMuc4", "mức độ phải từ 1 đến 3")]
    [InlineData("KyUcDieuKienLa", "manh mối điều kiện \"MM9\" không tồn tại")]
    [InlineData("HaiNoiCungLuc", "nhiều địa điểm")]
    [InlineData("LoiKhaiGiaKhongNhacGio", "lời khai giả")]
    [InlineData("KhongCoLoiKhaiGia", "lời khai giả")]
    [InlineData("TenVuAn151", "vượt quá giới hạn 150")]
    [InlineData("MaTamTrung", "bị trùng")]
    [InlineData("MaTamThieu", "Thiếu ma_tam")]
    [InlineData("ThoiDiemSai", "không đúng định dạng HH:mm")]
    [InlineData("DoKho0", "Độ khó")]
    [InlineData("Tuoi151", "tuổi phải từ")]
    [InlineData("BoiCanhRong", "Bối cảnh vụ án không được để trống")]
    public void ViPhamTungLuat_BaoLoi(string truongHop, string noiDungLoi)
    {
        var kq = KiemTra(v =>
        {
            var nanNhan = v.NhanVat[0];
            var hungThu = v.NhanVat[1];
            switch (truongHop)
            {
                case "HaiHungThu": v.NhanVat[2].LaHungThu = true; break;
                case "KhongHungThu": hungThu.LaHungThu = false; break;
                case "HaiNanNhan": v.NhanVat[2].LaNanNhan = true; break;
                case "KhongNanNhan": nanNhan.LaNanNhan = false; break;
                case "HungThuLaNanNhan": nanNhan.LaNanNhan = false; hungThu.LaNanNhan = true; break;
                case "MotManhMoiBatBuoc": v.ManhMoi[1].LaBatBuoc = false; break;
                case "ManhMoiKhongNguon": v.ManhMoi[0].DiaDiem = ""; break;
                case "ManhMoiDiaDiemLa": v.ManhMoi[0].DiaDiem = "DD9"; break;
                case "ManhMoiNguonLa": v.ManhMoi[2].NhanVatNguon = "NV9"; break;
                case "ManhMoiNguonNanNhan": v.ManhMoi[2].NhanVatNguon = nanNhan.MaTam; break;
                case "LoaiManhMoiSai": v.ManhMoi[0].Loai = "Khac"; break;
                case "BiMatMuc3KhongMoKhoa": hungThu.BiMat[0].ManhMoiMoKhoa = ""; break;
                case "BiMatMoKhoaLa": hungThu.BiMat[0].ManhMoiMoKhoa = "MM9"; break;
                case "BiMatMuc4": hungThu.BiMat[0].MucDo = 4; break;
                case "KyUcDieuKienLa": hungThu.KyUc[1].ManhMoiDieuKien = "MM9"; break;
                case "HaiNoiCungLuc": v.DongThoiGian[1].LaSuThat = true; v.DongThoiGian[1].ThoiDiem = "21:00"; break;
                case "LoiKhaiGiaKhongNhacGio": hungThu.KyUc[0].NoiDung = "Tôi ở nhà."; break;
                case "KhongCoLoiKhaiGia": hungThu.KyUc[0].LaSuThat = true; break;
                case "TenVuAn151": v.TenVuAn = new string('a', 151); break;
                case "MaTamTrung": v.DiaDiem[1].MaTam = "dd1"; break;
                case "MaTamThieu": v.ManhMoi[2].MaTam = " "; break;
                case "ThoiDiemSai": v.DongThoiGian[0].ThoiDiem = "25:99"; break;
                case "DoKho0": v.DoKho = 0; break;
                case "Tuoi151": hungThu.Tuoi = 151; break;
                case "BoiCanhRong": v.BoiCanh = "  "; break;
                default: throw new ArgumentException(truongHop);
            }
        });

        Assert.False(kq.HopLe);
        Assert.Contains(kq.Loi, loi => loi.Contains(noiDungLoi));
    }

    [Fact]
    public void ManhMoiCoDiaDiem_NguonLaNanNhan_VanHopLe()
    {
        var kq = KiemTra(v => v.ManhMoi[0].NhanVatNguon = v.NhanVat[0].MaTam);

        Assert.True(kq.HopLe, string.Join("; ", kq.Loi));
    }

    [Fact]
    public void SoNghiPhamNgoai3Den5_ChiCanhBao()
    {
        var kq = KiemTra(v => v.NhanVat.RemoveRange(3, 2));   // còn 2 nghi phạm
        // Lời khai của nhân vật đã xóa không còn nguồn → gỡ để chỉ kiểm tra cảnh báo.

        Assert.Contains(kq.CanhBao, c => c.Contains("hiện có 2"));
        Assert.True(kq.HopLe, string.Join("; ", kq.Loi));
    }

    [Fact]
    public void DanhSachNullVaPhanTuNull_BaoLoiKhongSap()
    {
        Assert.False(_validator.KiemTra(null).HopLe);
        Assert.False(_validator.KiemTra(new VuAnNhapDTO { NhanVat = null!, ManhMoi = null! }).HopLe);
        Assert.False(KiemTra(v => v.NhanVat.Add(null!)).HopLe);
    }

    [Theory]
    [InlineData("Lúc 21h tôi ở bếp", true)]
    [InlineData("Tầm 9 giờ", true)]
    [InlineData("21:15", true)]
    [InlineData("Cả buổi tối", true)]
    [InlineData("Tôi không biết", false)]
    [InlineData("", false)]
    public void NhacToiThoiGian(string noiDung, bool mongDoi)
        => Assert.Equal(mongDoi, CaseValidator.NhacToiThoiGian(noiDung));

    [Theory]
    [InlineData("21:15", true)]
    [InlineData("9:05", true)]
    [InlineData(" 00:00 ", true)]
    [InlineData("24:00", false)]
    [InlineData("21h15", false)]
    [InlineData(null, false)]
    public void ThuDocThoiDiem(string? chuoi, bool mongDoi)
        => Assert.Equal(mongDoi, CaseValidator.ThuDocThoiDiem(chuoi, out _));
}
