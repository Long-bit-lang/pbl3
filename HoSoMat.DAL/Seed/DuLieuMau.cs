using HoSoMat.DAL.Entities;
using HoSoMat.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace HoSoMat.DAL.Seed;

/// <summary>
/// Dữ liệu khởi tạo và vụ án mẫu "Đêm mưa ở biệt thự Hoa Sứ" (báo cáo mục 3.7).
/// Mọi hàm đều idempotent: chỉ thêm phần còn thiếu, so theo khóa tự nhiên
/// (TenVaiTro, LoaiAgent, (MaNhanVat, TinhHuong, NoiDung), TenDangNhap, TenVuAn) –
/// vì CSDL tạo bằng schema.sql đã có sẵn VaiTro, CauHinhAI và hai câu dự phòng dùng chung.
/// Vụ án mẫu chỉ được nạp trong lần tạo tài khoản biên kịch mặc định (xem <see cref="NapDuLieuMauAsync"/>).
/// </summary>
public static class DuLieuMau
{
    /// <summary>Tên vụ án mẫu (khóa tự nhiên để không nạp lại).</summary>
    public const string TenVuAnMau = "Đêm mưa ở biệt thự Hoa Sứ";

    // Tài khoản mặc định (mật khẩu được băm BCrypt khi nạp).
    public const string TenDangNhapQuanTri = "quantri";
    public const string MatKhauQuanTri = "QuanTri@123";
    public const string TenDangNhapBienKich = "bienkich";
    public const string MatKhauBienKich = "BienKich@123";
    public const string TenDangNhapNguoiChoi = "nguoichoi";
    public const string MatKhauNguoiChoi = "NguoiChoi@123";

    /// <summary>Hệ số công việc của BCrypt (giống AuthService).</summary>
    private const int HeSoBCrypt = 11;

    /// <summary>
    /// Nạp dữ liệu cơ bản cần để ứng dụng chạy (như phần 8 của schema.sql):
    /// 3 vai trò, 4 dòng cấu hình AI, các câu trả lời dự phòng dùng chung.
    /// </summary>
    public static async Task NapDuLieuCoBanAsync(HoSoMatDbContext db, CancellationToken ct = default)
    {
        await ThemVaiTroAsync(db, ct);
        await ThemCauHinhAIAsync(db, ct);
        await ThemCauDuPhongChungAsync(db, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Nạp toàn bộ dữ liệu mẫu trong MỘT giao dịch: dữ liệu cơ bản, 3 tài khoản mặc định
    /// (quantri, bienkich, nguoichoi) và vụ án mẫu "Đêm mưa ở biệt thự Hoa Sứ".
    /// Vụ án mẫu chỉ nạp khi tài khoản bienkich vừa được tạo trong chính lần này, nên biên kịch đổi tên hay xóa
    /// vụ mẫu thì lần khởi động sau không sinh bản mới.
    /// </summary>
    public static async Task NapDuLieuMauAsync(HoSoMatDbContext db, CancellationToken ct = default)
    {
        // Nếu bên gọi đã mở giao dịch thì dùng luôn giao dịch đó.
        IDbContextTransaction? giaoDich = null;
        if (db.Database.CurrentTransaction is null)
            giaoDich = await db.Database.BeginTransactionAsync(ct);

        try
        {
            await NapDuLieuCoBanAsync(db, ct);
            var (bienKich, vuaTaoBienKich) = await ThemTaiKhoanMacDinhAsync(db, ct);
            if (vuaTaoBienKich)
                await ThemVuAnMauAsync(db, bienKich, ct);

            if (giaoDich is not null)
                await giaoDich.CommitAsync(ct);
        }
        finally
        {
            // Chưa Commit mà đã Dispose thì giao dịch tự hoàn tác.
            if (giaoDich is not null)
                await giaoDich.DisposeAsync();
        }
    }

    // =====================================================================
    // Dữ liệu cơ bản
    // =====================================================================

    private static async Task ThemVaiTroAsync(HoSoMatDbContext db, CancellationToken ct)
    {
        var daCo = await db.VaiTros.Select(v => v.TenVaiTro).ToListAsync(ct);
        var canCo = new (string Ten, string MoTa)[]
        {
            (VaiTroTen.NguoiChoi, "Chơi game, xem lịch sử và bảng xếp hạng"),
            (VaiTroTen.BienKich, "Thiết kế vụ án, dùng agent biên kịch, duyệt bản nháp"),
            (VaiTroTen.QuanTri, "Quản lý tài khoản, cấu hình AI, xem nhật ký agent")
        };

        foreach (var (ten, moTa) in canCo)
        {
            if (!daCo.Contains(ten, StringComparer.OrdinalIgnoreCase))
                db.VaiTros.Add(new VaiTro { TenVaiTro = ten, MoTa = moTa });
        }
    }

    private static async Task ThemCauHinhAIAsync(HoSoMatDbContext db, CancellationToken ct)
    {
        var daCo = await db.CauHinhAIs.Select(c => c.LoaiAgent).ToListAsync(ct);
        // Mặc định: Ollama chạy cục bộ (miễn phí), giống phần dữ liệu khởi tạo của schema.sql.
        var canCo = new (string Loai, int MaxTokens, int SoLuot, int ThoiGianCho)[]
        {
            (LoaiAgent.NPC, 1024, 300, 60),
            (LoaiAgent.TroLy, 1024, 30, 60),
            (LoaiAgent.ThamPhan, 2048, 20, 120),
            (LoaiAgent.BienKich, 16000, 10, 300)
        };

        foreach (var (loai, maxTokens, soLuot, thoiGianCho) in canCo)
        {
            if (daCo.Contains(loai, StringComparer.OrdinalIgnoreCase))
                continue;
            db.CauHinhAIs.Add(new CauHinhAI
            {
                LoaiAgent = loai,
                NhaCungCap = NhaCungCapAI.Ollama,
                Model = MacDinhAI.ModelOllama,
                MaxTokens = maxTokens,
                SoLuotToiDaMoiNgay = soLuot,
                ThoiGianChoGiay = thoiGianCho,
                BatAI = true,
                NgayCapNhat = DateTime.Now
            });
        }
    }

    private static async Task ThemCauDuPhongChungAsync(HoSoMatDbContext db, CancellationToken ct)
    {
        // Hai câu đầu trùng nguyên văn với schema.sql để không bị nạp trùng.
        await ThemCauDuPhongNeuThieuAsync(db, null, TinhHuongDuPhong.MatKetNoi,
            "(Nhân vật im lặng, nhìn ra cửa sổ) ... Tôi cần một chút thời gian để suy nghĩ.", ct);
        await ThemCauDuPhongNeuThieuAsync(db, null, TinhHuongDuPhong.KhongBiet,
            "Tôi không biết gì về chuyện đó cả, thưa thám tử.", ct);
        await ThemCauDuPhongNeuThieuAsync(db, null, TinhHuongDuPhong.ChaoHoi,
            "Chào thám tử. Ngài muốn hỏi gì?", ct);
        await ThemCauDuPhongNeuThieuAsync(db, null, TinhHuongDuPhong.TucGian,
            "Tôi không muốn nói về chuyện này nữa.", ct);
    }

    /// <summary>Thêm câu dự phòng nếu chưa có câu trùng (MaNhanVat, TinhHuong, NoiDung).</summary>
    private static async Task ThemCauDuPhongNeuThieuAsync(HoSoMatDbContext db, int? maNhanVat, string tinhHuong,
        string noiDung, CancellationToken ct)
    {
        var daCo = await db.CauTraLoiDuPhongs.AnyAsync(c =>
                c.MaNhanVat == maNhanVat && c.TinhHuong == tinhHuong && c.NoiDung == noiDung,
            ct);
        if (!daCo)
            db.CauTraLoiDuPhongs.Add(new CauTraLoiDuPhong
            {
                MaNhanVat = maNhanVat,
                TinhHuong = tinhHuong,
                NoiDung = noiDung
            });
    }

    // =====================================================================
    // Tài khoản mặc định
    // =====================================================================

    /// <summary>
    /// Thêm 3 tài khoản mặc định nếu thiếu; trả về tài khoản biên kịch (người tạo vụ án mẫu) và cho biết nó có
    /// vừa được tạo hay không.
    /// </summary>
    private static async Task<(TaiKhoan BienKich, bool VuaTao)> ThemTaiKhoanMacDinhAsync(HoSoMatDbContext db,
        CancellationToken ct)
    {
        await ThemTaiKhoanNeuThieuAsync(db, TenDangNhapQuanTri, MatKhauQuanTri, "Quản trị viên", VaiTroTen.QuanTri, ct);
        var (bienKich, vuaTao) = await ThemTaiKhoanNeuThieuAsync(db, TenDangNhapBienKich, MatKhauBienKich,
            "Biên kịch Hoa Sứ", VaiTroTen.BienKich, ct);
        await ThemTaiKhoanNeuThieuAsync(db, TenDangNhapNguoiChoi, MatKhauNguoiChoi, "Người chơi thử",
            VaiTroTen.NguoiChoi, ct);
        await db.SaveChangesAsync(ct);
        return (bienKich, vuaTao);
    }

    private static async Task<(TaiKhoan TaiKhoan, bool VuaTao)> ThemTaiKhoanNeuThieuAsync(HoSoMatDbContext db,
        string tenDangNhap, string matKhau, string hoTen, string tenVaiTro, CancellationToken ct)
    {
        var tenThuong = tenDangNhap.ToLowerInvariant();
        var daCo = await db.TaiKhoans.FirstOrDefaultAsync(t => t.TenDangNhap.ToLower() == tenThuong, ct);
        if (daCo is not null)
            return (daCo, false);

        var vaiTro = await db.VaiTros.FirstAsync(v => v.TenVaiTro == tenVaiTro, ct);
        var taiKhoan = new TaiKhoan
        {
            TenDangNhap = tenDangNhap,
            MatKhauHash = BCrypt.Net.BCrypt.HashPassword(matKhau, HeSoBCrypt),
            HoTen = hoTen,
            VaiTro = vaiTro,
            TrangThai = true,
            NgayTao = DateTime.Now
        };
        db.TaiKhoans.Add(taiKhoan);
        return (taiKhoan, true);
    }

    // =====================================================================
    // Vụ án mẫu "Đêm mưa ở biệt thự Hoa Sứ"
    // =====================================================================

    private static async Task ThemVuAnMauAsync(HoSoMatDbContext db, TaiKhoan bienKich, CancellationToken ct)
    {
        if (await db.VuAns.AnyAsync(v => v.TenVuAn == TenVuAnMau, ct))
            return;

        var vuAn = new VuAn
        {
            TenVuAn = TenVuAnMau,
            TomTat = "Ông Trần Đình Khải, chủ xưởng gốm Hoa Sứ, được phát hiện tử vong trong thư phòng lúc 21h50 " +
                     "giữa đêm mưa bão. Hiện trường bị xáo trộn như có trộm đột nhập, nhưng biệt thự đã bị cô lập từ chiều.",
            BoiCanh = "Biệt thự Hoa Sứ nằm trên đồi thông ngoại ô Đà Lạt. Chiều nay mưa bão làm sạt lở con đường duy nhất " +
                      "xuống thị trấn, điện thoại mất sóng. Trong nhà chỉ có gia đình ông Trần Đình Khải (62 tuổi, chủ xưởng " +
                      "gốm Hoa Sứ) và người làm. Bữa tối kết thúc lúc 20h, ông Khải lên thư phòng làm việc như mọi ngày. " +
                      "21h50, bà Hạnh phát hiện ông tử vong trong thư phòng; ngăn kéo bị lục tung, cửa sổ mở toang như có " +
                      "trộm đột nhập. Bạn – một thám tử tư được ông Khải mời đến bàn công việc – cũng bị kẹt lại trong biệt thự.",
            DoKho = 3,
            DongCo = "Phạm Văn Lộc bí mật bán công thức men gốm của xưởng Hoa Sứ cho Công ty Gốm Thanh Vân để trả nợ. " +
                     "Tối hôm đó ông Khải phát hiện và dọa báo công an, nên Lộc ra tay để bịt đầu mối.",
            TrangThai = TrangThaiVuAn.XuatBan,
            NguoiTao = bienKich,
            NgayTao = DateTime.Now
            // MaHungThu để NULL: gán sau khi nhân vật đã được lưu (liên kết vòng VuAn ↔ NhanVat).
        };

        // ---------- Địa điểm ----------
        var thuPhong = ThemDiaDiem(vuAn, "Thư phòng",
            "Căn phòng ốp gỗ trên tầng hai. Thi thể ông Khải gục trên ghế bành cạnh bàn làm việc. Ngăn kéo bị lục tung, " +
            "cửa sổ mở toang, nước mưa hắt ướt thảm. Két sắt âm tường khép hờ, trên bàn còn một tách trà nguội.");
        var phongQuanGia = ThemDiaDiem(vuAn, "Phòng quản gia",
            "Căn phòng nhỏ, gọn gàng cạnh nhà bếp. Trên bàn là cuốn sổ chi tiêu ghi chép tỉ mỉ, một chiếc áo mưa còn ướt " +
            "treo sau cửa.");
        var hanhLangSau = ThemDiaDiem(vuAn, "Hành lang sau",
            "Lối đi lát gạch dẫn từ nhà bếp ra cửa sau và khu đổ rác. Sàn còn vương vệt bùn ướt.");
        var phongKhach = ThemDiaDiem(vuAn, "Phòng khách",
            "Phòng khách rộng ở tầng một, cầu thang gỗ dẫn lên thư phòng. Trên bàn nước còn chồng hồ sơ công việc của thư ký.");
        var nhaBep = ThemDiaDiem(vuAn, "Nhà bếp",
            "Bếp sạch sẽ, bát đĩa đã rửa và úp gọn. Ấm trà sứ Hoa Sứ đặt ngay ngắn trên kệ.");

        // ---------- Nhân vật ----------
        var khai = ThemNhanVat(vuAn, "Trần Đình Khải", 62, "Chủ xưởng gốm Hoa Sứ", "Nạn nhân",
            "Nghiêm khắc, cầu toàn", "Không thể thẩm vấn", laNanNhan: true);
        var hanh = ThemNhanVat(vuAn, "Lê Thị Hạnh", 58, "Nội trợ", "Vợ của nạn nhân",
            "Lạnh lùng, kiệm lời, coi trọng thể diện gia đình",
            "Xưng 'tôi', gọi thám tử là 'thám tử', trả lời ngắn gọn, đáp cụt lủn khi bị hỏi chuyện riêng");
        var quan = ThemNhanVat(vuAn, "Trần Minh Quân", 30, "Phó giám đốc xưởng gốm (danh nghĩa)", "Con trai của nạn nhân",
            "Nóng nảy, hay tránh ánh mắt, dễ cáu khi bị dồn ép",
            "Xưng 'tôi', nói nhanh, hay gắt gỏng, cộc lốc");
        var loc = ThemNhanVat(vuAn, "Phạm Văn Lộc", 45, "Quản gia", "Quản gia phục vụ gia đình 20 năm",
            "Lễ phép, chu đáo, điềm tĩnh, luôn tỏ ra trung thành",
            "Xưng 'tôi', gọi thám tử là 'ngài', nói chậm rãi, lễ độ, dùng nhiều kính ngữ");   // HUNG THỦ
        var trang = ThemNhanVat(vuAn, "Nguyễn Thu Trang", 27, "Thư ký riêng", "Thư ký của nạn nhân",
            "Cẩn thận, rụt rè, sợ bị liên lụy và mất việc",
            "Xưng 'em', gọi thám tử là 'anh/chị', nói lí nhí, hay ngập ngừng");

        // ---------- Manh mối ----------
        var m1 = ThemManhMoi(vuAn, "Tách trà còn cặn thuốc ngủ",
            "Tách trà sứ trên bàn làm việc của ông Khải. Đáy tách còn lớp cặn trắng; kiểm tra sơ bộ cho thấy có thuốc ngủ liều cao.",
            LoaiManhMoi.VatChung, thuPhong, null, laBatBuoc: true);
        var m2 = ThemManhMoi(vuAn, "Biên nhận chuyển tiền từ công ty gốm đối thủ",
            "Biên nhận chuyển khoản 500 triệu đồng từ Công ty Gốm Thanh Vân cho Phạm Văn Lộc, kẹp trong sổ chi tiêu.",
            LoaiManhMoi.TaiLieu, phongQuanGia, null, laBatBuoc: true);
        ThemManhMoi(vuAn, "Lời khai của Trang về khay trà lúc 21h15",
            "Trang khai: lúc 21h15 cô thấy quản gia Lộc bưng khay trà đi lên thư phòng, khoảng mười phút sau mới quay xuống.",
            LoaiManhMoi.LoiKhai, null, trang, laBatBuoc: true);
        var m4 = ThemManhMoi(vuAn, "Két sắt mở, thiếu một xấp tiền",
            "Két sắt âm tường khép hờ, không bị phá khóa – người mở biết mật mã. Thiếu một xấp tiền mặt, giấy tờ quan trọng vẫn còn nguyên.",
            LoaiManhMoi.VatChung, thuPhong, null, laBatBuoc: false);
        ThemManhMoi(vuAn, "Dấu giày dính bùn ở cửa sau",
            "Vệt giày dính bùn đỏ từ cửa sau vào tới nhà bếp, cỡ giày nam khoảng 41.",
            LoaiManhMoi.VatChung, hanhLangSau, null, laBatBuoc: false);

        // ---------- Bí mật (MucDo, manh mối mở khóa) ----------
        ThemBiMat(hanh, "Biết chồng định sửa di chúc, chuyển phần lớn tài sản cho quỹ từ thiện của xưởng gốm.", 2, null);
        ThemBiMat(hanh, "Đang có quan hệ tình cảm bên ngoài, tối đó bà nhắn tin cho người ấy trong phòng ngủ (không liên quan vụ án).", 1, null);
        ThemBiMat(quan, "Nợ cờ bạc hơn 300 triệu. Lúc 21h00 lẻn vào thư phòng lấy một xấp tiền trong két (biết mật mã); " +
                        "lúc đó cha vẫn còn sống, đang nghe điện thoại ngoài ban công.", 2, m4);
        // Bí mật mức 3 của hung thủ cũng là "lời thú tội" ở màn kết quả nên viết ngôi thứ nhất.
        ThemBiMat(loc, "Thưa ngài, chính tôi đã làm. Tôi bán trộm công thức men gốm cho Công ty Gốm Thanh Vân để trả nợ, " +
                       "tối nay bị ông chủ phát hiện. 21h15 tôi bỏ thuốc ngủ vào trà mang lên thư phòng; 21h35 tôi quay lại " +
                       "ra tay khi ông đã ngủ mê, rồi lục tung ngăn kéo, mở cửa sổ để dựng hiện trường giả.", 3, m2);
        ThemBiMat(trang, "Lúc 21h15 thấy Lộc bưng khay trà lên thư phòng nhưng giấu vì sợ mất việc.", 2, m1);

        // ---------- Ký ức (ChuDe, LaSuThat, điều kiện, NoiDung) ----------
        // Lê Thị Hạnh
        ThemKyUc(hanh, "buổi tối, ở đâu lúc 21h", true, null,
            "Sau bữa tối tôi về phòng ngủ đọc sách từ khoảng 20h30. Gần 21h50 tôi mang thuốc huyết áp sang thư phòng " +
            "cho ông nhà thì thấy ông ấy đã… (giọng lạc đi).");
        ThemKyUc(hanh, "di chúc, tài sản", false, null,
            "Tài sản là chuyện của ông nhà, tôi không quan tâm và cũng không biết gì về di chúc.");
        ThemKyUc(hanh, "quản gia Lộc", true, null,
            "Lộc làm ở đây hai mươi năm, rất chu đáo. Có điều dạo gần đây anh ta hay lén ra ngoài gọi điện, mặt mày bồn chồn.");
        ThemKyUc(hanh, "Quân, con trai", true, null,
            "Thằng Quân dạo này hay xin tiền bố nó, hai bố con cãi nhau suốt.");
        ThemKyUc(hanh, "cửa sau, dấu giày", true, null,
            "Cửa sau thường chỉ người làm đi lại để đổ rác. Tôi chưa bao giờ ra đó.");

        // Trần Minh Quân
        ThemKyUc(quan, "tối qua, ở đâu lúc 21h", false, null,
            "Tôi ở trong phòng cả tối, chơi game, đeo tai nghe nên chẳng nghe thấy gì.");
        ThemKyUc(quan, "tối qua, ở đâu lúc 21h", true, m4,
            "Thôi được rồi… khoảng 21h tôi lẻn vào thư phòng lấy một xấp tiền trong két để trả nợ. Lúc đó bố tôi vẫn còn " +
            "sống, đang nghe điện thoại ngoài ban công. Tôi lấy tiền rồi đi ngay, thề đấy!");
        ThemKyUc(quan, "két sắt, tiền", false, null,
            "Két sắt? Tôi đâu biết mật mã.");
        ThemKyUc(quan, "nợ nần, cờ bạc", false, null,
            "Tôi không nợ ai cả, đừng nghe người ta đồn.");
        ThemKyUc(quan, "nợ nần, cờ bạc", true, m4,
            "Tôi nợ hơn ba trăm triệu tiền cá độ… nhưng tôi không bao giờ hại bố mình.");
        ThemKyUc(quan, "bố, gia đình", true, null,
            "Bố tôi khó tính, lúc nào cũng chê tôi vô dụng. Nhưng giết người thì không.");
        ThemKyUc(quan, "cầu thang, tiếng động", true, null,
            "Tối đó tôi nghe có tiếng ai đi lên cầu thang hai lần, tôi không để ý là ai.");

        // Phạm Văn Lộc
        ThemKyUc(loc, "tối qua, ở đâu lúc 21h", false, null,
            "Thưa ngài, từ 21h tôi ở dưới nhà bếp lau dọn, rửa bát, không hề lên lầu.");
        ThemKyUc(loc, "trà, khay trà", false, null,
            "Tối nay ông chủ không gọi trà, thưa ngài.");
        ThemKyUc(loc, "trà, khay trà", true, m1,
            "(khựng lại) …Vâng, tôi có mang trà lên lúc 21h15 theo lệnh ông chủ. Tôi đặt khay xuống rồi đi ngay, lúc đó " +
            "ông chủ vẫn khỏe mạnh.");
        ThemKyUc(loc, "công ty đối thủ, tiền", false, null,
            "Tôi chưa từng liên lạc với ai bên công ty đối thủ, thưa ngài.");
        ThemKyUc(loc, "công ty đối thủ, tiền", true, m2,
            "…Đúng là tôi có nhận tiền của họ, tôi nợ nần quá. Nhưng tôi thề không làm hại ông chủ!");
        ThemKyUc(loc, "cửa sau, đổ rác, dấu giày", true, null,
            "Khoảng 21h45 tôi ra cửa sau đổ rác, trời mưa to nên giày dính bùn, thưa ngài.");
        ThemKyUc(loc, "ông chủ", true, null,
            "Tôi phục vụ ông chủ hai mươi năm. Ông nghiêm khắc nhưng đối xử với tôi rất tốt.");

        // Nguyễn Thu Trang
        const string loiKhaiThatCuaTrang =
            "(cúi mặt) Em xin lỗi… lúc 21h15 em thấy chú Lộc bưng khay trà đi lên thư phòng, khoảng mười phút sau " +
            "chú mới xuống. Em sợ mất việc nên không dám nói.";
        ThemKyUc(trang, "tối qua, ở đâu lúc 21h", false, null,
            "Em ngồi ở phòng khách soạn hồ sơ cho ông chủ, không thấy ai đi lại ạ.");
        ThemKyUc(trang, "tối qua, ở đâu lúc 21h", true, m1, loiKhaiThatCuaTrang);
        ThemKyUc(trang, "trà, khay trà", false, null,
            "Em không để ý chuyện trà nước đâu ạ.");
        ThemKyUc(trang, "trà, khay trà", true, m1, loiKhaiThatCuaTrang);
        ThemKyUc(trang, "công việc, xưởng gốm", true, null,
            "Mấy tuần nay ông chủ rất bực vì mẫu men mới bị Công ty Gốm Thanh Vân tung ra y hệt. Ông nói trong nhà có kẻ phản bội.");

        // ---------- Dòng thời gian thật (LaSuThat = 1) ----------
        ThemSuKien(vuAn, 19, 0, "Cả nhà dùng bữa tối", null, phongKhach, true);
        ThemSuKien(vuAn, 20, 0, "Ông Khải lên thư phòng làm việc", khai, thuPhong, true);
        ThemSuKien(vuAn, 20, 30, "Ông Khải gọi Lộc lên thư phòng, chất vấn chuyện công thức men bị lộ", loc, thuPhong, true);
        ThemSuKien(vuAn, 20, 30, "Bà Hạnh về phòng ngủ đọc sách", hanh, null, true);
        ThemSuKien(vuAn, 21, 0, "Quân lẻn vào thư phòng lấy tiền trong két khi ông Khải ra ban công nghe điện thoại",
            quan, thuPhong, true);
        ThemSuKien(vuAn, 21, 15, "Lộc bưng khay trà có thuốc ngủ lên thư phòng", loc, thuPhong, true);
        ThemSuKien(vuAn, 21, 15, "Trang ở phòng khách nhìn thấy Lộc bưng khay trà lên lầu", trang, phongKhach, true);
        ThemSuKien(vuAn, 21, 35, "Lộc quay lại thư phòng, ra tay khi ông Khải đã ngủ mê rồi dựng hiện trường giả",
            loc, thuPhong, true);
        ThemSuKien(vuAn, 21, 45, "Lộc ra cửa sau đổ rác, giày dính bùn", loc, hanhLangSau, true);
        ThemSuKien(vuAn, 21, 50, "Bà Hạnh phát hiện thi thể ông Khải", hanh, thuPhong, true);

        // ---------- Dòng thời gian theo lời khai (LaSuThat = 0) ----------
        ThemSuKien(vuAn, 21, 0, "Quân khai ở trong phòng ngủ chơi game cả tối", quan, null, false);
        ThemSuKien(vuAn, 21, 15, "Lộc khai đang lau dọn dưới nhà bếp, không lên lầu", loc, nhaBep, false);
        ThemSuKien(vuAn, 21, 15, "Trang khai ngồi soạn hồ sơ ở phòng khách, không thấy ai đi lại", trang, phongKhach, false);

        // Theo dõi cả đồ thị vụ án (địa điểm, nhân vật, manh mối, bí mật, ký ức, sự kiện) ở trạng thái Added.
        db.VuAns.Add(vuAn);

        // ---------- Câu trả lời dự phòng riêng của từng nhân vật ----------
        ThemCauDuPhongRieng(db, hanh, "(gật đầu lạnh nhạt) Thám tử cần hỏi gì thì hỏi nhanh.",
            "Tôi đã nói hết rồi. Xin đừng xúc phạm gia đình tôi.");
        ThemCauDuPhongRieng(db, quan, "Lại hỏi nữa à? Hỏi nhanh đi.",
            "Đủ rồi! Tôi không phải tội phạm!");
        ThemCauDuPhongRieng(db, loc, "Kính chào ngài thám tử. Tôi có thể giúp gì cho ngài?",
            "Thưa ngài, tôi đã phục vụ gia đình này hai mươi năm, xin ngài đừng nghi oan cho tôi.");
        ThemCauDuPhongRieng(db, trang, "Dạ… em chào anh/chị. Em biết gì sẽ nói ạ.",
            "Em… em không biết gì thật mà…");

        // Bước 1: lưu vụ án với MaHungThu = NULL cùng toàn bộ nội dung con.
        await db.SaveChangesAsync(ct);

        // Bước 2: nhân vật đã có mã → gán hung thủ rồi lưu (cùng giao dịch của NapDuLieuMauAsync).
        vuAn.HungThu = loc;
        await db.SaveChangesAsync(ct);
    }

    // ---------- Hàm tạo dữ liệu con (gắn vào đồ thị thực thể của vụ án) ----------

    private static DiaDiem ThemDiaDiem(VuAn vuAn, string ten, string moTa)
    {
        var diaDiem = new DiaDiem { TenDiaDiem = ten, MoTa = moTa };
        vuAn.DiaDiems.Add(diaDiem);
        return diaDiem;
    }

    private static NhanVat ThemNhanVat(VuAn vuAn, string hoTen, byte tuoi, string ngheNghiep, string quanHeNanNhan,
        string tinhCach, string cachNoiChuyen, bool laNanNhan = false)
    {
        var nhanVat = new NhanVat
        {
            HoTen = hoTen,
            Tuoi = tuoi,
            NgheNghiep = ngheNghiep,
            QuanHeNanNhan = quanHeNanNhan,
            TinhCach = tinhCach,
            CachNoiChuyen = cachNoiChuyen,
            LaNanNhan = laNanNhan
        };
        vuAn.NhanVats.Add(nhanVat);
        return nhanVat;
    }

    private static ManhMoi ThemManhMoi(VuAn vuAn, string ten, string moTa, string loai, DiaDiem? diaDiem,
        NhanVat? nhanVatNguon, bool laBatBuoc)
    {
        var manhMoi = new ManhMoi
        {
            TenManhMoi = ten,
            MoTa = moTa,
            Loai = loai,
            DiaDiem = diaDiem,
            NhanVatNguon = nhanVatNguon,
            LaBatBuoc = laBatBuoc
        };
        vuAn.ManhMois.Add(manhMoi);
        return manhMoi;
    }

    private static void ThemBiMat(NhanVat nhanVat, string noiDung, byte mucDo, ManhMoi? manhMoiMoKhoa)
        => nhanVat.BiMats.Add(new BiMat { NoiDung = noiDung, MucDo = mucDo, ManhMoiMoKhoa = manhMoiMoKhoa });

    private static void ThemKyUc(NhanVat nhanVat, string chuDe, bool laSuThat, ManhMoi? manhMoiDieuKien, string noiDung)
        => nhanVat.KyUcs.Add(new KyUc
        {
            ChuDe = chuDe,
            LaSuThat = laSuThat,
            ManhMoiDieuKien = manhMoiDieuKien,
            NoiDung = noiDung
        });

    private static void ThemSuKien(VuAn vuAn, int gio, int phut, string moTa, NhanVat? nhanVat, DiaDiem? diaDiem,
        bool laSuThat)
        => vuAn.DongThoiGians.Add(new DongThoiGian
        {
            ThoiDiem = new TimeOnly(gio, phut),
            MoTa = moTa,
            NhanVat = nhanVat,
            DiaDiem = diaDiem,
            LaSuThat = laSuThat
        });

    /// <summary>Câu chào hỏi và câu tức giận riêng của nhân vật (thêm cùng lúc với vụ án mới).</summary>
    private static void ThemCauDuPhongRieng(HoSoMatDbContext db, NhanVat nhanVat, string chaoHoi, string tucGian)
    {
        db.CauTraLoiDuPhongs.Add(new CauTraLoiDuPhong
        {
            NhanVat = nhanVat,
            TinhHuong = TinhHuongDuPhong.ChaoHoi,
            NoiDung = chaoHoi
        });
        db.CauTraLoiDuPhongs.Add(new CauTraLoiDuPhong
        {
            NhanVat = nhanVat,
            TinhHuong = TinhHuongDuPhong.TucGian,
            NoiDung = tucGian
        });
    }
}
