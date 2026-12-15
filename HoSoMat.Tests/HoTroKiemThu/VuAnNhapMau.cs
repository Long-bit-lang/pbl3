using HoSoMat.DTO;

namespace HoSoMat.Tests.HoTroKiemThu;

/// <summary>Bản nháp vụ án hợp lệ (4 nghi phạm, 1 nạn nhân) để test sửa dần cho sai.</summary>
public static class VuAnNhapMau
{
    public static VuAnNhapDTO HopLe()
    {
        static NhanVatNhapDTO Nv(string ma, string hoTen) => new()
        {
            MaTam = ma,
            HoTen = hoTen,
            Tuoi = 30,
            NgheNghiep = "Nhân viên",
            QuanHeNanNhan = "Đồng nghiệp",
            TinhCach = "Trầm lặng",
            CachNoiChuyen = "Ngắn gọn"
        };

        var nanNhan = Nv("NV1", "Đỗ Văn An");
        nanNhan.LaNanNhan = true;
        var hungThu = Nv("NV2", "Vũ Thị Bích");
        hungThu.LaHungThu = true;
        hungThu.BiMat.Add(new BiMatNhapDTO { NoiDung = "Là hung thủ.", MucDo = 3, ManhMoiMoKhoa = "MM2" });
        hungThu.KyUc.Add(new KyUcNhapDTO { ChuDe = "ở đâu", NoiDung = "Lúc 21h tôi ở nhà.", LaSuThat = false });
        hungThu.KyUc.Add(new KyUcNhapDTO { ChuDe = "ở đâu", NoiDung = "Tôi đã ở kho.", ManhMoiDieuKien = "MM1" });

        return new VuAnNhapDTO
        {
            TenVuAn = "Bóng tối trong kho lạnh",
            TomTat = "Quản đốc tử vong trong kho lạnh.",
            BoiCanh = "Một nhà máy chế biến ở ngoại ô.",
            DoKho = 3,
            DongCo = "Che giấu việc biển thủ.",
            NhanVat = { nanNhan, hungThu, Nv("NV3", "Ngô Văn Cường"), Nv("NV4", "Lý Thị Dung"), Nv("NV5", "Hồ Văn Em") },
            DiaDiem =
            {
                new DiaDiemNhapDTO { MaTam = "DD1", TenDiaDiem = "Kho lạnh", MoTa = "Lạnh buốt." },
                new DiaDiemNhapDTO { MaTam = "DD2", TenDiaDiem = "Phòng kế toán" }
            },
            ManhMoi =
            {
                new ManhMoiNhapDTO { MaTam = "MM1", TenManhMoi = "Chìa khóa kho", MoTa = "Chìa dự phòng.", DiaDiem = "DD1", LaBatBuoc = true },
                new ManhMoiNhapDTO { MaTam = "MM2", TenManhMoi = "Sổ quỹ", MoTa = "Số liệu bị sửa.", Loai = LoaiManhMoi.TaiLieu, DiaDiem = "DD2", LaBatBuoc = true },
                new ManhMoiNhapDTO { MaTam = "MM3", TenManhMoi = "Lời khai bảo vệ", MoTa = "Thấy bóng người.", Loai = LoaiManhMoi.LoiKhai, NhanVatNguon = "NV3" }
            },
            DongThoiGian =
            {
                new SuKienNhapDTO { ThoiDiem = "21:00", MoTa = "Bích vào kho.", NhanVat = "NV2", DiaDiem = "DD1" },
                new SuKienNhapDTO { ThoiDiem = "9:05", MoTa = "Bích khai ở phòng kế toán.", NhanVat = "NV2", DiaDiem = "DD2", LaSuThat = false }
            }
        };
    }
}
