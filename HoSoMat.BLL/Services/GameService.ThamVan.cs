using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using Microsoft.Extensions.Logging;

namespace HoSoMat.BLL.Services;

// UC06 – Thẩm vấn nhân vật, UC07 – Đưa bằng chứng đối chất.
public partial class GameService
{
    /// <summary>Hành động mở đầu khi nhân vật (chế độ dự phòng) buộc phải khai thật trước bằng chứng.</summary>
    private const string HanhDongKhiBiVachTran = "(Im lặng một lúc rồi thở dài)";

    /// <summary>Thông tin chuẩn bị cho một lượt hỏi (bước 1–3), dùng lại sau khi agent trả lời.</summary>
    /// <param name="ManhMoiTruoc">Mã manh mối đã thu TRƯỚC lượt hỏi – để tính manh mối mới.</param>
    /// <param name="BangChungLienQuan">Bằng chứng đính kèm mở khóa bí mật/ký ức của nhân vật.</param>
    /// <param name="LoiKhaiThatMoKhoa">Nội dung các ký ức thật vừa được bằng chứng mở khóa (cho câu dự phòng).</param>
    private sealed record ThongTinLuotHoi(
        int MaPhien,
        HashSet<int> ManhMoiTruoc,
        bool BangChungLienQuan,
        List<string> LoiKhaiThatMoKhoa);

    /// <summary>
    /// Mở phiên thẩm vấn với một nhân vật (không phải nạn nhân): dùng phiên mới nhất của nhân vật trong lượt chơi
    /// hoặc tạo mới, bảo đảm có bản ghi thái độ, trả về tối đa <see cref="LuatChoi.SoTinNhanHienThiToiDa"/> tin nhắn
    /// gần nhất.
    /// </summary>
    public async Task<PhienThamVanDTO> MoPhienThamVanAsync(int maLuotChoi, int maNhanVat, CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiDangChoiAsync(uow, toi, maLuotChoi, ct);
        var nhanVat = await DieuTraService.TaiNghiPhamAsync(uow, luot, maNhanVat, ct);

        var phien = await uow.ThamVan.LayPhienMoiNhatAsync(maLuotChoi, maNhanVat, ct);
        bool phienMoi = phien is null;
        if (phien is null)
        {
            phien = new PhienThamVan { MaLuotChoi = maLuotChoi, MaNhanVat = maNhanVat, BatDau = DateTime.Now };
            uow.Them(phien);
        }
        var thaiDo = await DieuTraService.LayHoacTaoThaiDoAsync(uow, maLuotChoi, maNhanVat, ct);
        await uow.SaveChangesAsync(ct);

        var tinNhans = phienMoi
            ? new List<TinNhan>()
            : await uow.ThamVan.LayTinNhanAsync(phien.MaPhien, LuatChoi.SoTinNhanHienThiToiDa, ct);
        var daThamVan = (await uow.ThamVan.LayNhanVatDaThamVanAsync(maLuotChoi, ct)).ToHashSet();

        return new PhienThamVanDTO
        {
            MaPhien = phien.MaPhien,
            MaLuotChoi = maLuotChoi,
            NhanVat = DieuTraService.AnhXaNhanVatCongKhai(nhanVat, new[] { thaiDo }, daThamVan),
            TinNhans = tinNhans.Select(DieuTraService.AnhXaTinNhan).ToList()
        };
    }

    /// <summary>
    /// Hỏi nhân vật một câu, có thể kèm bằng chứng để đối chất (UC06/UC07).
    /// 1) Kiểm tra; 2) lưu tin nhắn của người chơi; 3) bằng chứng liên quan → nhân vật căng thẳng hơn;
    /// 4) gọi agent nghi phạm (hoặc dự phòng khi AI tắt / hết lượt / lỗi); 5) bằng chứng liên quan → hệ thống
    /// tự ghi các manh mối lời khai đủ điều kiện; 6) lưu câu trả lời; 7) trả thái độ mới và manh mối mới.
    /// </summary>
    /// <param name="tienTrinh">Nhận toàn bộ câu trả lời tích lũy (hiệu ứng gõ chữ).</param>
    public async Task<PhanHoiNpcDTO> ThamVanAsync(int maLuotChoi, int maNhanVat, string cauHoi, int? maManhMoiDinhKem,
        IProgress<string>? tienTrinh = null, CancellationToken ct = default)
    {
        var toi = NguoiDungHienTai();
        var noiDungHoi = (cauHoi ?? "").Trim();
        if (noiDungHoi.Length == 0)
            throw new NghiepVuException("Vui lòng nhập câu hỏi cho nhân vật.");
        if (noiDungHoi.Length > LuatChoi.DoDaiCauHoiToiDa)
            throw new NghiepVuException($"Câu hỏi quá dài (tối đa {LuatChoi.DoDaiCauHoiToiDa} ký tự).");
        using var luotAI = _gioiHanAI.Giu(toi.MaTaiKhoan);

        // Bước 1–3: một UoW ngắn, đóng lại trước khi gọi agent (không giữ kết nối/giao dịch khi chờ AI).
        var luotHoi = await GhiCauHoiAsync(toi, maLuotChoi, maNhanVat, noiDungHoi, maManhMoiDinhKem, ct);
        var nguCanh = new NguCanhCongCu(toi.MaTaiKhoan, maLuotChoi, maNhanVat, luotHoi.MaPhien, maManhMoiDinhKem);

        // Bước 4: gọi agent nghi phạm hoặc chuyển sang dự phòng.
        string? traLoi = null;
        string? thongBao = null;
        string tinhHuongLoi = TinhHuongDuPhong.KhongBiet;

        var cauHinh = await _nhatKy.LayCauHinhAsync(LoaiAgent.NPC, ct) ?? new CauHinhAIDTO { LoaiAgent = LoaiAgent.NPC };
        if (!cauHinh.BatAI)
        {
            thongBao = "AI đang tắt – nhân vật trả lời bằng câu có sẵn.";
        }
        else if (!await _nhatKy.ConLuotAsync(toi.MaTaiKhoan, LoaiAgent.NPC, ct))
        {
            thongBao = "Bạn đã dùng hết lượt hỏi AI hôm nay.";
        }
        else
        {
            try
            {
                var yeuCau = new YeuCauNpc(toi.MaTaiKhoan, maLuotChoi, maNhanVat, luotHoi.MaPhien, noiDungHoi,
                    maManhMoiDinhKem);
                var phanHoi = await _npcAgent.TraLoiAsync(yeuCau, tienTrinh, ct);
                var noiDung = phanHoi?.NoiDung?.Trim();
                if (string.IsNullOrEmpty(noiDung))
                {
                    tinhHuongLoi = TinhHuongDuPhong.MatKetNoi;
                    thongBao = "AI không trả lời được câu này – nhân vật trả lời bằng câu có sẵn.";
                }
                else
                {
                    traLoi = noiDung;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw; // người chơi chủ động hủy: không trả lời dự phòng (tin nhắn câu hỏi vẫn được giữ)
            }
            catch (Exception ex)
            {
                // Mất kết nối, quá thời gian chờ, mô hình từ chối...: game vẫn tiếp tục bằng câu dự phòng.
                _nhatKyMayChu.LogWarning(ex,
                    "Agent nghi phạm lỗi ở lượt chơi {MaLuotChoi}, nhân vật {MaNhanVat}; dùng câu dự phòng",
                    maLuotChoi, maNhanVat);
                tinhHuongLoi = TinhHuongDuPhong.MatKetNoi;
                thongBao = TaoThongBaoLoiAI(ex, "nhân vật trả lời bằng câu có sẵn");
            }
        }

        // Từ đây chỉ còn vài lệnh CSDL ngắn, không hủy giữa chừng: câu trả lời (đã tốn lượt AI, có thể đã hiện hết
        // trên màn hình) và manh mối phải được lưu kể cả khi người chơi vừa rời trang. Nếu không, lịch sử chỉ còn
        // câu hỏi mà mất câu trả lời.
        var khongHuy = CancellationToken.None;

        // Bước 5: bằng chứng đúng → hệ thống tự ghi manh mối lời khai đủ điều kiện vào sổ tay
        // (kể cả khi mô hình quên gọi tiet_lo_manh_moi hoặc đang ở chế độ dự phòng).
        // Bước này lỗi (vd thẻ khác vừa thu cùng manh mối → trùng khóa chính, CSDL chập chờn) thì bỏ qua: không được
        // làm mất câu trả lời đã tốn lượt AI. Mỗi lệnh của DieuTraService dùng UoW riêng, nên bản ghi lỗi không còn bị
        // theo dõi khi bước 6 lưu bằng UoW mới.
        if (luotHoi.BangChungLienQuan)
        {
            try
            {
                await TuDongTietLoManhMoiAsync(nguCanh, khongHuy);
            }
            catch (Exception ex)
            {
                _nhatKyMayChu.LogWarning(ex,
                    "Không tự ghi được manh mối lời khai ở lượt chơi {MaLuotChoi}, nhân vật {MaNhanVat}",
                    maLuotChoi, maNhanVat);
            }
        }

        bool laDuPhong = traLoi is null;
        if (traLoi is null)
        {
            traLoi = await TaoCauTraLoiDuPhongAsync(maNhanVat, luotHoi, noiDungHoi, tinhHuongLoi, khongHuy);
            tienTrinh?.Report(traLoi);
        }

        // Bước 6–7: lưu câu trả lời của nhân vật, đọc thái độ mới nhất và manh mối mới của lượt hỏi.
        await using var uow = _uowFactory.Tao();
        var tinNpc = new TinNhan
        {
            MaPhien = luotHoi.MaPhien,
            NguoiGui = NguoiGuiTinNhan.NPC,
            NoiDung = traLoi,
            ThoiGian = DateTime.Now
        };
        uow.Them(tinNpc);
        await uow.SaveChangesAsync(khongHuy);

        var thaiDo = await uow.LuotChoi.LayThaiDoAsync(maLuotChoi, maNhanVat, khongHuy);
        var daThu = await uow.LuotChoi.LayManhMoiDaThuAsync(maLuotChoi, khongHuy);

        return new PhanHoiNpcDTO
        {
            NoiDung = traLoi,
            DoTinTuong = thaiDo?.DoTinTuong ?? DieuTraService.TinTuongMacDinh,
            DoCangThang = thaiDo?.DoCangThang ?? DieuTraService.CangThangMacDinh,
            ManhMoiMoi = daThu.Where(m => !luotHoi.ManhMoiTruoc.Contains(m.MaManhMoi))
                              .OrderBy(m => m.ThoiGian)
                              .Select(DieuTraService.AnhXaManhMoiDaThu)
                              .ToList(),
            LaDuPhong = laDuPhong,
            ThongBao = thongBao,
            MaTinNhan = tinNpc.MaTinNhan
        };
    }

    /// <summary>Bước 1–3 của lượt hỏi: kiểm tra, lưu tin nhắn người chơi, tăng căng thẳng khi đối chất đúng.</summary>
    private async Task<ThongTinLuotHoi> GhiCauHoiAsync(TaiKhoanDTO toi, int maLuotChoi, int maNhanVat, string cauHoi,
        int? maBangChung, CancellationToken ct)
    {
        await using var uow = _uowFactory.Tao();
        var luot = await TaiLuotChoiDangChoiAsync(uow, toi, maLuotChoi, ct);
        // Trần số câu hỏi của lượt, xét trước khi ghi gì (trang trả câu hỏi về ô nhập). Đếm rồi ghi không bị chen ngang:
        // ThamVanAsync đang giữ lượt AI duy nhất của tài khoản sở hữu lượt chơi (GioiHanYeuCauAI).
        if (await uow.ThamVan.DemCauHoiAsync(maLuotChoi, ct) >= LuatChoi.SoCauHoiMoiLuotToiDa)
            throw new NghiepVuException($"Bạn đã hỏi đủ {LuatChoi.SoCauHoiMoiLuotToiDa} câu, mức tối đa của một lượt chơi. " +
                                        "Hãy xem lại sổ tay rồi đưa ra kết luận.");
        await DieuTraService.TaiNghiPhamAsync(uow, luot, maNhanVat, ct);

        var daThu = await uow.LuotChoi.LayMaManhMoiDaThuAsync(maLuotChoi, ct);
        if (maBangChung is int maDaDua && !daThu.Contains(maDaDua))
            throw new NghiepVuException("Chỉ có thể đưa ra bằng chứng đã có trong sổ tay.");

        // Dùng phiên mới nhất của nhân vật hoặc tạo phiên mới.
        var phien = await uow.ThamVan.LayPhienMoiNhatAsync(maLuotChoi, maNhanVat, ct);
        if (phien is null)
        {
            phien = new PhienThamVan { MaLuotChoi = maLuotChoi, MaNhanVat = maNhanVat, BatDau = DateTime.Now };
            uow.Them(phien);
            await uow.SaveChangesAsync(ct); // cần MaPhien cho tin nhắn
        }

        // Bằng chứng "liên quan" = mở khóa bí mật hoặc ký ức của chính nhân vật này (UC07 bước 4).
        bool lienQuan = false;
        var loiKhaiThat = new List<string>();
        if (maBangChung is int ma)
        {
            var biMats = await uow.VuAn.LayBiMatTheoNhanVatAsync(maNhanVat, ct);
            var kyUcMoKhoa = (await uow.VuAn.LayKyUcTheoNhanVatAsync(maNhanVat, ct))
                             .Where(k => k.MaManhMoiDieuKien == ma)
                             .OrderBy(k => k.MaKyUc)
                             .ToList();
            lienQuan = kyUcMoKhoa.Count > 0 || biMats.Any(b => b.MaManhMoiMoKhoa == ma);
            loiKhaiThat = kyUcMoKhoa.Where(k => k.LaSuThat)
                                    .Select(k => k.NoiDung.Trim())
                                    .Where(s => s.Length > 0)
                                    .Distinct()
                                    .ToList();
        }

        // Bước 3 (UC07 bước 5): bị đối chất bằng bằng chứng đúng → độ căng thẳng tăng.
        var thaiDo = await DieuTraService.LayHoacTaoThaiDoAsync(uow, maLuotChoi, maNhanVat, ct);
        if (lienQuan)
        {
            thaiDo.DoCangThang = DieuTraService.KepThaiDo(thaiDo.DoCangThang + LuatChoi.TangCangThangKhiDoiChat);
            thaiDo.CapNhatLuc = DateTime.Now;
        }

        // Bước 2: lưu câu hỏi – được giữ lại kể cả khi agent lỗi.
        uow.Them(new TinNhan
        {
            MaPhien = phien.MaPhien,
            NguoiGui = NguoiGuiTinNhan.NguoiChoi,
            NoiDung = cauHoi,
            MaManhMoiDinhKem = maBangChung,
            ThoiGian = DateTime.Now
        });
        await uow.SaveChangesAsync(ct);

        return new ThongTinLuotHoi(phien.MaPhien, daThu, lienQuan, loiKhaiThat);
    }

    /// <summary>Ghi mọi manh mối lời khai mà nhân vật hiện đủ điều kiện khai (luật kiểm tra trong DieuTraService).</summary>
    private async Task TuDongTietLoManhMoiAsync(NguCanhCongCu nguCanh, CancellationToken ct)
    {
        var coTheKhai = await _dieuTra.LayManhMoiCoTheKhaiAsync(nguCanh, ct) ?? new List<ManhMoiCoTheKhaiDTO>();
        foreach (var manhMoi in coTheKhai)
            await _dieuTra.TietLoManhMoiAsync(nguCanh, manhMoi.MaManhMoi, ct);
    }

    /// <summary>
    /// Câu trả lời dự phòng: bằng chứng liên quan → ghép các ký ức thật vừa mở khóa (mở đầu bằng hành động trong ngoặc);
    /// ngược lại chọn CauTraLoiDuPhong theo tình huống: người chơi chào hỏi → ChaoHoi, AI tắt/hết lượt → KhongBiet,
    /// lỗi → MatKetNoi.
    /// </summary>
    private async Task<string> TaoCauTraLoiDuPhongAsync(int maNhanVat, ThongTinLuotHoi luotHoi, string cauHoi,
        string tinhHuongLoi, CancellationToken ct)
    {
        string tinhHuong;
        if (luotHoi.BangChungLienQuan)
        {
            if (luotHoi.LoiKhaiThatMoKhoa.Count > 0)
            {
                var ghep = string.Join(" ", luotHoi.LoiKhaiThatMoKhoa);
                return ghep.StartsWith('(') ? ghep : $"{HanhDongKhiBiVachTran} {ghep}";
            }
            tinhHuong = TinhHuongDuPhong.TucGian; // bị dồn ép nhưng không có ký ức nào để khai
        }
        else if (XuLyChuoi.LaLoiChao(cauHoi))
        {
            // Chỉ đáp lời chào khi người chơi thật sự chào (câu hỏi thật ở đầu phiên không nhận câu chào lạc đề).
            tinhHuong = TinhHuongDuPhong.ChaoHoi;
        }
        else
        {
            tinhHuong = tinhHuongLoi;
        }

        await using var uow = _uowFactory.Tao();
        var cacCau = (await uow.CauTraLoiDuPhong.LayAsync(maNhanVat, tinhHuong, ct))
                     .Where(c => !string.IsNullOrWhiteSpace(c.NoiDung))
                     .ToList();
        // Câu riêng của nhân vật trước, không có thì dùng câu chung.
        var cauRieng = cacCau.Where(c => c.MaNhanVat == maNhanVat).ToList();
        var nguon = cauRieng.Count > 0 ? cauRieng : cacCau;
        return nguon.Count > 0 ? nguon[Random.Shared.Next(nguon.Count)].NoiDung.Trim() : CauDuPhongMacDinh(tinhHuong);
    }

    /// <summary>Câu dự phòng cố định khi CSDL chưa có câu cho tình huống.</summary>
    private static string CauDuPhongMacDinh(string tinhHuong) => tinhHuong switch
    {
        TinhHuongDuPhong.ChaoHoi => "Chào thám tử. Ngài muốn hỏi gì?",
        TinhHuongDuPhong.TucGian => "Tôi không muốn nói về chuyện này nữa.",
        TinhHuongDuPhong.MatKetNoi => "(Nhân vật im lặng, nhìn ra cửa sổ) ... Tôi cần một chút thời gian để suy nghĩ.",
        _ => "Tôi không biết gì về chuyện đó cả, thưa thám tử."
    };

    /// <summary>
    /// Thông báo ngắn cho người chơi khi agent lỗi. Không kèm ex.Message: trên web mọi người chơi sẽ thấy địa chỉ
    /// máy chủ AI, đường dẫn tệp prompt hay lỗi SQL. Chi tiết đã được ghi vào nhật ký máy chủ (và AgentLog).
    /// </summary>
    private static string TaoThongBaoLoiAI(Exception ex, string hauQua)
    {
        // Quá giờ thật đến từ tầng AI đã được bọc: AgentException / LlmException với InnerException là
        // OperationCanceledException.
        bool quaGio = ex is OperationCanceledException or TimeoutException
                      || ex.InnerException is OperationCanceledException or TimeoutException;
        string lyDo = quaGio ? "AI phản hồi quá thời gian chờ" : "AI tạm thời không trả lời được";
        return $"{lyDo} – {hauQua}.";
    }
}
