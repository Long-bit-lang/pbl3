using System.Text;
using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.DAL.Entities;
using HoSoMat.DAL.Repositories;
using HoSoMat.DTO;
using Microsoft.Extensions.Logging;

namespace HoSoMat.BLL.Services;

// UC09 – Yêu cầu gợi ý, UC10 – Kết luận vụ án, xem kết quả.
public partial class GameService
{
    internal const string GoiYChungKhiLoi =
        "Hãy đọc lại sổ tay, khám phá kỹ từng địa điểm và trò chuyện thêm với các nhân vật.";

    // =====================================================================
    // UC09 – Gợi ý
    // =====================================================================

    /// <summary>
    /// Gợi ý tăng dần (tối đa <see cref="LuatChoi.SoGoiYToiDa"/> lần – lần vượt quá báo lỗi, TC14). Cấp độ = số lần đã dùng.
    /// Gọi agent trợ lý nếu AI bật và còn lượt; lỗi → gợi ý dự phòng sinh bằng mã (không nói đáp án).
    /// Ở gợi ý cuối cùng hệ thống trao thêm một manh mối bắt buộc còn thiếu tìm được ở hiện trường (NguonThu = GoiY).
    /// Lượt gợi ý bị trừ trước khi gọi agent; từ đó yêu cầu chạy tới cùng (không theo <paramref name="ct"/>) và nội dung
    /// được lưu vào GoiYDaNhan, để gợi ý đã trả điểm không mất khi người chơi rời trang giữa chừng.
    /// </summary>
    public async Task<GoiYDTO> YeuCauGoiYAsync(int maLuotChoi, CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        using var luotAI = _gioiHanAI.Giu(toi.MaTaiKhoan);
        var (capDo, manhMoiTang) = await TruLuotGoiYAsync(toi, maLuotChoi, ct);

        // Lượt đã trừ: soạn lỗi (vd CSDL chập chờn khi đọc cấu hình, hạn mức, sổ tay) vẫn trả gợi ý chung thay vì để
        // người chơi mất lượt mà không nhận gì.
        string noiDung;
        bool laDuPhong;
        try
        {
            (noiDung, laDuPhong) = await SoanGoiYAsync(toi, maLuotChoi, capDo);
        }
        catch (Exception ex)
        {
            _nhatKyMayChu.LogWarning(ex, "Không soạn được gợi ý đã trừ lượt ở lượt chơi {MaLuotChoi}; trả gợi ý chung",
                maLuotChoi);
            (noiDung, laDuPhong) = (GoiYChungKhiLoi, true);
        }

        await using (var uow = _uowFactory.Tao())
        {
            uow.Them(new GoiYDaNhan
            {
                MaLuotChoi = maLuotChoi,
                CapDo = (byte)capDo,
                NoiDung = noiDung,
                LaDuPhong = laDuPhong,
                ThoiGian = DateTime.Now
            });
            await uow.SaveChangesAsync(CancellationToken.None);
        }

        return new GoiYDTO
        {
            NoiDung = noiDung,
            SoGoiYConLai = Math.Max(0, LuatChoi.SoGoiYToiDa - capDo),
            ManhMoiMoi = manhMoiTang,
            LaDuPhong = laDuPhong
        };
    }

    /// <summary>
    /// Trừ một lượt gợi ý và (ở lần cuối) trao manh mối bắt buộc còn thiếu trong một giao dịch. Việc trừ so khớp rồi
    /// tăng trong một lệnh UPDATE nên hai yêu cầu cùng lúc (bấm hai lần, hai thẻ trình duyệt) không cùng được tính.
    /// </summary>
    private async Task<(int CapDo, ManhMoiDaThuDTO? ManhMoiTang)> TruLuotGoiYAsync(TaiKhoanDTO toi, int maLuotChoi,
        CancellationToken ct)
    {
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiDangChoiAsync(uow, toi, maLuotChoi, ct);
        if (luot.SoGoiYDaDung >= LuatChoi.SoGoiYToiDa)
            throw new NghiepVuException($"Bạn đã dùng hết {LuatChoi.SoGoiYToiDa} lượt gợi ý của vụ án này.");

        await using var giaoDich = await uow.BatDauGiaoDichAsync(ct);
        if (!await uow.LuotChoi.TangSoGoiYAsync(maLuotChoi, luot.SoGoiYDaDung, ct))
            throw new NghiepVuException(
                "Lượt chơi vừa thay đổi (có yêu cầu gợi ý khác hoặc lượt chơi đã kết thúc). Hãy tải lại sổ tay.");
        int capDo = luot.SoGoiYDaDung + 1;

        ManhMoiDaThuDTO? manhMoiTang = null;
        if (capDo >= LuatChoi.SoGoiYToiDa)
        {
            var daThu = await uow.LuotChoi.LayMaManhMoiDaThuAsync(maLuotChoi, ct);
            var manhMoiThuong = (await uow.VuAn.LayManhMoiTheoVuAnAsync(luot.MaVuAn, ct))
                                .Where(m => m.LaBatBuoc && m.MaDiaDiem.HasValue && !daThu.Contains(m.MaManhMoi))
                                .OrderBy(m => m.MaManhMoi)
                                .FirstOrDefault();
            if (manhMoiThuong is not null)
            {
                var banGhi = new ManhMoiDaThu
                {
                    MaLuotChoi = maLuotChoi,
                    MaManhMoi = manhMoiThuong.MaManhMoi,
                    NguonThu = NguonThuManhMoi.GoiY,
                    ThoiGian = DateTime.Now
                };
                uow.Them(banGhi);
                await uow.SaveChangesAsync(ct);
                manhMoiTang = DieuTraService.AnhXaManhMoiDaThu(manhMoiThuong, banGhi.NguonThu, banGhi.ThoiGian);
            }
        }
        await giaoDich.XacNhanAsync(ct);
        return (capDo, manhMoiTang);
    }

    /// <summary>
    /// Nội dung gợi ý: agent trợ lý nếu AI bật và còn lượt; tắt, hết lượt, lỗi hay rỗng thì dự phòng sinh bằng mã.
    /// Không nhận CancellationToken: lượt đã trừ nên gợi ý phải soạn xong (agent tự giới hạn thời gian chờ).
    /// </summary>
    private async Task<(string NoiDung, bool LaDuPhong)> SoanGoiYAsync(TaiKhoanDTO toi, int maLuotChoi, int capDo)
    {
        var cauHinh = await _nhatKy.LayCauHinhAsync(LoaiAgent.TroLy) ?? new CauHinhAIDTO { LoaiAgent = LoaiAgent.TroLy };
        if (cauHinh.BatAI && await _nhatKy.ConLuotAsync(toi.MaTaiKhoan, LoaiAgent.TroLy))
        {
            try
            {
                var goiY = (await _troLyAgent.GoiYAsync(toi.MaTaiKhoan, maLuotChoi, capDo))?.Trim();
                if (!string.IsNullOrEmpty(goiY)) return (goiY, false);
            }
            catch (Exception ex)
            {
                _nhatKyMayChu.LogWarning(ex, "Agent trợ lý lỗi ở lượt chơi {MaLuotChoi}; dùng gợi ý dự phòng",
                    maLuotChoi);
            }
        }

        var nguCanh = new NguCanhCongCu(toi.MaTaiKhoan, maLuotChoi);
        var conThieu = await _dieuTra.XemManhMoiConThieuAsync(nguCanh);
        var soTay = await _dieuTra.XemSoTayAsync(nguCanh);
        return (TaoNoiDungGoiYDuPhong(capDo, conThieu, soTay), true);
    }

    /// <summary>
    /// Gợi ý dự phòng sinh bằng mã, chi tiết tăng theo cấp độ: chỉ dựa trên SỐ LƯỢNG/LOẠI manh mối bắt buộc còn thiếu
    /// và các nghi phạm chưa thẩm vấn – không nêu tên hung thủ, không nêu tên manh mối.
    /// </summary>
    internal static string TaoNoiDungGoiYDuPhong(int capDo, ManhMoiConThieuDTO? conThieu, SoTayDTO? soTay)
    {
        var sb = new StringBuilder();
        int soThieu = conThieu?.SoLuongConThieu ?? 0;
        var chuaThamVan = soTay?.NhanVats.Where(n => !n.LaNanNhan && !n.DaThamVan).Select(n => n.HoTen).ToList()
                          ?? new List<string>();

        if (soThieu == 0)
        {
            sb.Append("Bạn đã có đủ những manh mối quan trọng nhất. ");
            sb.Append(capDo <= 1
                ? "Hãy đọc lại sổ tay và tìm chỗ mâu thuẫn giữa các lời khai."
                : "Hãy đối chiếu thời điểm trong từng lời khai với bằng chứng: ai nói dối về nơi mình có mặt, và vì sao?");
        }
        else if (capDo <= 1)
        {
            sb.Append($"Bạn vẫn còn thiếu {soThieu} manh mối quan trọng. ");
            sb.Append("Hãy khám phá kỹ từng địa điểm và trò chuyện thêm với các nhân vật.");
        }
        else
        {
            var theoLoai = conThieu?.TheoLoai ?? new Dictionary<string, int>();
            var moTaLoai = theoLoai.Where(p => p.Value > 0)
                                   .OrderBy(p => p.Key)
                                   .Select(p => $"{p.Value} {TenLoaiManhMoi(p.Key)}")
                                   .ToList();
            sb.Append($"Còn {soThieu} manh mối quan trọng chưa tìm thấy");
            sb.Append(moTaLoai.Count > 0 ? $" ({string.Join(", ", moTaLoai)}). " : ". ");
            foreach (var loai in theoLoai.Where(p => p.Value > 0).Select(p => p.Key).OrderBy(k => k))
                sb.Append(LoiKhuyenTheoLoai(loai)).Append(' ');
        }

        if (capDo >= 2 && chuaThamVan.Count > 0)
            sb.Append($" Bạn chưa thẩm vấn: {string.Join(", ", chuaThamVan)}.");
        if (capDo >= LuatChoi.SoGoiYToiDa)
            sb.Append(" Hãy đưa những bằng chứng đã có cho đúng người để buộc họ nói thật.");

        return string.Join(" ", sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string TenLoaiManhMoi(string loai) => loai switch
    {
        LoaiManhMoi.VatChung => "vật chứng",
        LoaiManhMoi.TaiLieu => "tài liệu",
        LoaiManhMoi.LoiKhai => "lời khai",
        _ => "manh mối khác"
    };

    private static string LoiKhuyenTheoLoai(string loai) => loai switch
    {
        LoaiManhMoi.VatChung => "Hãy quan sát thật kỹ đồ vật ở những nơi xảy ra sự việc.",
        LoaiManhMoi.TaiLieu => "Giấy tờ quan trọng thường được cất ở chỗ riêng tư của ai đó.",
        LoaiManhMoi.LoiKhai => "Có người đã chứng kiến điều gì đó nhưng chưa dám nói – hãy đưa ra bằng chứng phù hợp hoặc tạo lòng tin để họ mở lời.",
        _ => "Hãy xem xét lại mọi nơi và mọi người liên quan."
    };

    // =====================================================================
    // UC10 – Kết luận vụ án
    // =====================================================================

    /// <summary>
    /// Kết luận vụ án: BLL tự xác định đúng/sai hung thủ và đủ manh mối; KetLuan được lưu TRƯỚC (DiemLapLuan null)
    /// để agent thẩm phán đọc hồ sơ; agent chấm lập luận (lỗi → điểm dự phòng theo tỉ lệ manh mối bắt buộc được nhắc tới,
    /// NhanXetAI = null); cuối cùng cập nhật KetLuan + LuotChoi (Thang/Thua, KetThuc, Diem) trong một giao dịch.
    /// </summary>
    public async Task<KetQuaVuAnDTO> KetLuanAsync(int maLuotChoi, int maNhanVatBiBuocToi, string lapLuan,
        CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        var noiDungLapLuan = (lapLuan ?? "").Trim();
        if (noiDungLapLuan.Length < LuatChoi.DoDaiLapLuanToiThieu)
            throw new NghiepVuException($"Lập luận cần tối thiểu {LuatChoi.DoDaiLapLuanToiThieu} ký tự.");
        if (noiDungLapLuan.Length > LuatChoi.DoDaiLapLuanToiDa)
            throw new NghiepVuException($"Lập luận tối đa {LuatChoi.DoDaiLapLuanToiDa} ký tự.");
        using var luotAI = _gioiHanAI.Giu(toi.MaTaiKhoan);

        var thoiDiemKetLuan = DateTime.Now;
        bool dungHungThu;
        bool duManhMoi;
        List<string> tenManhMoiBatBuoc;

        // Bước 1–3: kiểm tra, so với đáp án, lưu KetLuan (chưa có điểm lập luận).
        await using (var uow = _uowFactory.Tao())
        {
            var luot = await TaiLuotChoiDangChoiAsync(uow, toi, maLuotChoi, ct);
            var daThu = await uow.LuotChoi.LayMaManhMoiDaThuAsync(maLuotChoi, ct);
            if (daThu.Count == 0)
                throw new NghiepVuException("Bạn cần thu thập ít nhất một manh mối trước khi kết luận.");
            var nghiPham = await DieuTraService.TaiNghiPhamAsync(uow, luot, maNhanVatBiBuocToi, ct,
                "Không thể buộc tội nạn nhân.");
            var vuAn = await DieuTraService.TaiVuAnAsync(uow, luot, ct);
            var batBuoc = (await uow.VuAn.LayManhMoiTheoVuAnAsync(vuAn.MaVuAn, ct)).Where(m => m.LaBatBuoc).ToList();

            dungHungThu = vuAn.MaHungThu.HasValue && vuAn.MaHungThu.Value == nghiPham.MaNhanVat;
            duManhMoi = batBuoc.All(m => daThu.Contains(m.MaManhMoi));
            tenManhMoiBatBuoc = batBuoc.OrderBy(m => m.MaManhMoi).Select(m => m.TenManhMoi).ToList();

            // Lần kết luận trước bị gián đoạn (lượt vẫn DangChoi) thì ghi đè lên bản cũ (MaLuotChoi là UNIQUE).
            var ketLuan = await uow.LuotChoi.LayKetLuanAsync(maLuotChoi, ct);
            if (ketLuan is null)
            {
                ketLuan = new KetLuan { MaLuotChoi = maLuotChoi };
                uow.Them(ketLuan);
            }
            ketLuan.MaNhanVatBiBuocToi = nghiPham.MaNhanVat;
            ketLuan.NhanVatBiBuocToi = nghiPham;
            ketLuan.LapLuan = noiDungLapLuan;
            ketLuan.DungHungThu = dungHungThu;
            ketLuan.DiemLapLuan = null;
            ketLuan.NhanXetAI = null;
            ketLuan.ThoiGian = thoiDiemKetLuan;
            await uow.SaveChangesAsync(ct);
        }

        // Bước 4: agent thẩm phán chấm chất lượng lập luận (không giữ giao dịch khi chờ agent).
        DanhGiaDTO? danhGia = null;
        var cauHinh = await _nhatKy.LayCauHinhAsync(LoaiAgent.ThamPhan, ct)
                      ?? new CauHinhAIDTO { LoaiAgent = LoaiAgent.ThamPhan };
        if (cauHinh.BatAI && await _nhatKy.ConLuotAsync(toi.MaTaiKhoan, LoaiAgent.ThamPhan, ct))
        {
            try
            {
                danhGia = await _thamPhanAgent.ChamLapLuanAsync(toi.MaTaiKhoan, maLuotChoi, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw; // KetLuan đã lưu nhưng lượt vẫn DangChoi – người chơi có thể kết luận lại
            }
            catch (Exception ex)
            {
                _nhatKyMayChu.LogWarning(ex, "Agent thẩm phán lỗi ở lượt chơi {MaLuotChoi}; dùng điểm dự phòng",
                    maLuotChoi);
            }
        }

        int diemLapLuan;
        string? nhanXet;
        if (danhGia is not null)
        {
            diemLapLuan = Math.Clamp(danhGia.DiemLapLuan, 0, 100);
            nhanXet = string.IsNullOrWhiteSpace(danhGia.NhanXet) ? null : danhGia.NhanXet.Trim();
        }
        else
        {
            // 4a. Dự phòng: tỉ lệ manh mối bắt buộc được nhắc tới trong lập luận.
            diemLapLuan = CongThucDiem.TinhDiemLapLuanDuPhong(noiDungLapLuan, tenManhMoiBatBuoc);
            nhanXet = null;
        }

        // Bước 5: tính điểm, cập nhật KetLuan + LuotChoi trong MỘT giao dịch.
        await using (var uow = _uowFactory.Tao())
        {
            await using var giaoDich = await uow.BatDauGiaoDichAsync(ct);
            var luot = await TaiLuotChoiDangChoiAsync(uow, toi, maLuotChoi, ct);
            var ketLuan = await uow.LuotChoi.LayKetLuanAsync(maLuotChoi, ct)
                          ?? throw new NghiepVuException("Không tìm thấy kết luận vừa lưu. Vui lòng kết luận lại.");
            // Trong lúc chờ thẩm phán, một kết luận nộp từ thẻ khác đã ghi đè bản này: yêu cầu đó sẽ chốt lượt.
            if (ketLuan.ThoiGian != thoiDiemKetLuan)
                throw new NghiepVuException(
                    "Bạn vừa nộp một kết luận khác cho lượt chơi này ở thẻ hoặc cửa sổ khác; kết luận nộp sau được dùng.");

            double soPhutChoi = Math.Max(0, (thoiDiemKetLuan - luot.BatDau).TotalMinutes);
            int diem = CongThucDiem.Tinh(dungHungThu, duManhMoi, diemLapLuan, luot.SoGoiYDaDung, soPhutChoi);
            var trangThai = dungHungThu ? TrangThaiLuotChoi.Thang : TrangThaiLuotChoi.Thua;

            ketLuan.DiemLapLuan = (byte)diemLapLuan;
            ketLuan.NhanXetAI = nhanXet;
            await uow.SaveChangesAsync(ct);
            // Chốt lượt có điều kiện (còn DangChoi); không chốt được thì thoát mà không xác nhận → hủy điểm vừa ghi.
            if (!await uow.LuotChoi.KetThucAsync(maLuotChoi, trangThai, thoiDiemKetLuan, diem, ct))
                throw new LuotChoiDaKetThucException(LuotVuaKetThuc);
            await giaoDich.XacNhanAsync(ct);
            luot.TrangThai = trangThai;
            luot.KetThuc = thoiDiemKetLuan;
            luot.Diem = diem;

            // Bước 6: kết quả kèm lời thú tội của hung thủ và dòng thời gian thật.
            var ketQua = await TaoKetQuaAsync(uow, luot, ketLuan, ct);
            ketQua.DuManhMoi = duManhMoi;
            return ketQua;
        }
    }

    /// <summary>Kết quả của lượt chơi đã kết luận (Thang/Thua).</summary>
    public async Task<KetQuaVuAnDTO> LayKetQuaAsync(int maLuotChoi, CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        await using var uow = _uowFactory.Tao();
        var luot = await DieuTraService.TaiLuotChoiAsync(uow, toi.MaTaiKhoan, maLuotChoi, ct);
        if (luot.TrangThai == TrangThaiLuotChoi.DangChoi)
            throw new NghiepVuException("Lượt chơi chưa kết thúc nên chưa có kết quả.");
        if (luot.TrangThai == TrangThaiLuotChoi.Bo)
            throw new NghiepVuException("Lượt chơi này đã bị bỏ dở nên không có kết quả.");

        var ketLuan = await uow.LuotChoi.LayKetLuanAsync(maLuotChoi, ct)
                      ?? throw new KhongTimThayException("Không tìm thấy kết luận của lượt chơi.");
        return await TaoKetQuaAsync(uow, luot, ketLuan, ct);
    }

    /// <summary>Ghép kết quả: đúng/sai, điểm, nhận xét, hung thủ, lời thú tội, dòng thời gian thật.</summary>
    private static async Task<KetQuaVuAnDTO> TaoKetQuaAsync(IUnitOfWork uow, LuotChoi luot, KetLuan ketLuan,
        CancellationToken ct)
    {
        var vuAn = await DieuTraService.TaiVuAnAsync(uow, luot, ct);
        // Đủ manh mối tính theo sổ tay lúc nộp kết luận, như khi chấm điểm: manh mối thu ở thẻ khác trong lúc chờ
        // thẩm phán (lượt vẫn DangChoi) không được làm trang kết quả hiện +200 mà tổng điểm đã lưu không có.
        var daThu = (await uow.LuotChoi.LayManhMoiDaThuAsync(luot.MaLuotChoi, ct))
                    .Where(m => m.ThoiGian <= ketLuan.ThoiGian)
                    .Select(m => m.MaManhMoi)
                    .ToHashSet();
        var batBuoc = (await uow.VuAn.LayManhMoiTheoVuAnAsync(vuAn.MaVuAn, ct)).Where(m => m.LaBatBuoc).ToList();
        var nghiPham = ketLuan.NhanVatBiBuocToi ?? await uow.VuAn.LayNhanVatAsync(ketLuan.MaNhanVatBiBuocToi, ct);
        var hungThu = vuAn.MaHungThu is int maHungThu ? await uow.VuAn.LayNhanVatAsync(maHungThu, ct) : null;
        var biMatHungThu = hungThu is null
            ? new List<BiMat>()
            : await uow.VuAn.LayBiMatTheoNhanVatAsync(hungThu.MaNhanVat, ct);
        var dongThoiGian = await uow.VuAn.LayDongThoiGianAsync(vuAn.MaVuAn, true, ct);
        double soPhutChoi = luot.KetThuc is DateTime ketThuc ? Math.Max(0, (ketThuc - luot.BatDau).TotalMinutes) : 0;

        return new KetQuaVuAnDTO
        {
            MaLuotChoi = luot.MaLuotChoi,
            TenVuAn = vuAn.TenVuAn,
            TrangThai = luot.TrangThai,
            DungHungThu = ketLuan.DungHungThu,
            DuManhMoi = batBuoc.All(m => daThu.Contains(m.MaManhMoi)),
            Diem = luot.Diem ?? 0,
            DiemLapLuan = ketLuan.DiemLapLuan ?? 0,
            NhanXetAI = ketLuan.NhanXetAI,
            TenNghiPhamBiBuocToi = nghiPham?.HoTen ?? "",
            TenHungThu = hungThu?.HoTen ?? "(vụ án chưa xác định hung thủ)",
            LoiThuToi = TaoLoiThuToi(biMatHungThu, vuAn.DongCo),
            DongCo = vuAn.DongCo,
            DongThoiGianThat = dongThoiGian.Where(s => s.LaSuThat)
                                           .OrderBy(s => s.ThoiDiem)
                                           .Select(DieuTraService.AnhXaSuKien)
                                           .ToList(),
            SoGoiYDaDung = luot.SoGoiYDaDung,
            SoPhutChoi = Math.Round(soPhutChoi, 1)
        };
    }

    /// <summary>Lời thú tội = (các) bí mật mức cao nhất của hung thủ, kèm động cơ của vụ án.</summary>
    private static string TaoLoiThuToi(List<BiMat> biMatHungThu, string? dongCo)
    {
        var cacPhan = new List<string>();
        if (biMatHungThu.Count > 0)
        {
            int mucCaoNhat = biMatHungThu.Max(b => b.MucDo);
            cacPhan.AddRange(biMatHungThu.Where(b => b.MucDo == mucCaoNhat)
                                         .OrderBy(b => b.MaBiMat)
                                         .Select(b => b.NoiDung.Trim())
                                         .Where(s => s.Length > 0));
        }

        // Động cơ (văn tường thuật) nằm ở đoạn riêng để không lẫn vào lời của hung thủ.
        var loiThuToi = string.Join(" ", cacPhan);
        var dongCoGon = dongCo?.Trim() ?? "";
        if (dongCoGon.Length > 0 && !loiThuToi.Contains(dongCoGon))
            loiThuToi = $"{loiThuToi}\n\nĐộng cơ: {dongCoGon}".TrimStart();

        return loiThuToi.Length > 0 ? loiThuToi : "Hung thủ không để lại lời thú tội nào.";
    }
}
