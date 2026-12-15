namespace HoSoMat.DAL;

/// <summary>
/// Các câu lệnh SQL dùng chung cho migration, bộ khởi tạo CSDL và kiểm thử:
/// view vw_BangXepHang và thủ tục sp_KiemTraHanMucAI (y như database/schema.sql).
/// Lưu ý: mỗi hằng là MỘT lô lệnh (CREATE VIEW/PROCEDURE phải đứng đầu lô), không chứa "GO".
/// </summary>
public static class SqlScripts
{
    /// <summary>
    /// View bảng xếp hạng cho SQL Server (giống hệt schema.sql, dùng ISNULL). Tổng điểm và số vụ đã phá lấy theo
    /// lượt kết luận đầu tiên của mỗi vụ án; số lượt chơi đếm mọi lượt; không tính lượt chơi thử của tác giả.
    /// </summary>
    public const string TaoViewBangXepHang = """
        CREATE VIEW vw_BangXepHang AS
        SELECT tk.MaTaiKhoan, tk.HoTen,
               COUNT(CASE WHEN lc.ThuTu = 1 AND lc.TrangThai = 'Thang' THEN 1 END) AS SoVuDaPha,
               COUNT(lc.MaLuotChoi) AS SoLuotChoi,
               ISNULL(SUM(CASE WHEN lc.ThuTu = 1 AND lc.TrangThai IN ('Thang','Thua') THEN lc.Diem END), 0) AS TongDiem
        FROM TaiKhoan tk
        LEFT JOIN (
            -- Chỉ lượt kết luận (Thắng/Thua) ĐẦU TIÊN của mỗi cặp (tài khoản, vụ án) có ThuTu = 1 được tính điểm
            -- và vụ đã phá. Lượt tác giả chơi vụ án của chính mình (chơi thử) bị loại khỏi cả ba cột.
            SELECT l.MaLuotChoi, l.MaTaiKhoan, l.TrangThai, l.Diem,
                   ROW_NUMBER() OVER (PARTITION BY l.MaTaiKhoan, l.MaVuAn
                       ORDER BY CASE WHEN l.TrangThai IN ('Thang','Thua') THEN 0 ELSE 1 END, l.KetThuc, l.MaLuotChoi) AS ThuTu
            FROM LuotChoi l
            JOIN VuAn v ON v.MaVuAn = l.MaVuAn AND v.MaNguoiTao <> l.MaTaiKhoan
        ) lc ON lc.MaTaiKhoan = tk.MaTaiKhoan
        GROUP BY tk.MaTaiKhoan, tk.HoTen;
        """;

    /// <summary>
    /// View bảng xếp hạng bằng SQL di động (COALESCE thay cho ISNULL) – dùng cho SQLite khi kiểm thử.
    /// </summary>
    public static readonly string TaoViewBangXepHangDiDong = TaoViewBangXepHang.Replace("ISNULL(", "COALESCE(");

    /// <summary>Thủ tục kiểm tra hạn mức gọi AI trong ngày (SQL Server, giống hệt schema.sql).</summary>
    public const string TaoThuTucKiemTraHanMucAI = """
        CREATE PROCEDURE sp_KiemTraHanMucAI
            @MaTaiKhoan INT,
            @LoaiAgent  VARCHAR(20),
            @ConLuot    BIT OUTPUT
        AS
        BEGIN
            SET NOCOUNT ON;
            DECLARE @ToiDa INT, @DaDung INT, @Bat BIT;
            SELECT @ToiDa = SoLuotToiDaMoiNgay, @Bat = BatAI
            FROM CauHinhAI WHERE LoaiAgent = @LoaiAgent;

            SELECT @DaDung = COUNT(*) FROM AgentLog
            WHERE MaTaiKhoan = @MaTaiKhoan AND LoaiAgent = @LoaiAgent
              AND TenTool IS NULL
              AND ThoiDiem >= CAST(CAST(SYSDATETIME() AS DATE) AS DATETIME2);

            SET @ConLuot = CASE WHEN ISNULL(@Bat, 0) = 1 AND @DaDung < ISNULL(@ToiDa, 0)
                                THEN 1 ELSE 0 END;
        END;
        """;

    /// <summary>Lệnh gọi thủ tục (tham số @ConLuot là OUTPUT).</summary>
    public const string GoiThuTucKiemTraHanMucAI =
        "EXEC sp_KiemTraHanMucAI @MaTaiKhoan, @LoaiAgent, @ConLuot OUTPUT";

    /// <summary>Xóa view (dùng trong Down() của migration).</summary>
    public const string XoaViewBangXepHang = "DROP VIEW IF EXISTS vw_BangXepHang;";

    /// <summary>Xóa thủ tục (dùng trong Down() của migration).</summary>
    public const string XoaThuTucKiemTraHanMucAI = "DROP PROCEDURE IF EXISTS sp_KiemTraHanMucAI;";
}
