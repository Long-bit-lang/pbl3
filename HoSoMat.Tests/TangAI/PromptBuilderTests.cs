using System.Text.RegularExpressions;
using HoSoMat.AI;
using HoSoMat.AI.Agents;
using HoSoMat.DTO;

namespace HoSoMat.Tests.TangAI;

public sealed class PromptBuilderTests : IDisposable
{
    private readonly string _thuMuc = Directory.CreateTempSubdirectory("hsm_prompt_").FullName;
    private readonly PromptBuilder _macDinh = new(); // đọc Prompts/*.txt cạnh tệp chạy

    public void Dispose() => Directory.Delete(_thuMuc, recursive: true);

    private static HoSoNpcDTO HoSo() => new()
    {
        HoTen = "Phạm Văn Lộc", Tuoi = 45, NgheNghiep = "Quản gia", QuanHeNanNhan = "Người làm 20 năm",
        TinhCach = "Điềm tĩnh", CachNoiChuyen = "Gọi thám tử là 'ngài'", TenVuAn = "Đêm mưa ở biệt thự Hoa Sứ",
        BoiCanh = "Biệt thự trên đồi.", DoTinTuong = 55, DoCangThang = 75,
        ChuDeNhayCam = new() { "tiền", " tiền ", "", "khay trà" },
    };

    private static void KhongConBien(string prompt) => Assert.DoesNotMatch(new Regex(@"\{[A-Za-z]\w*\}"), prompt);

    [Theory]
    [InlineData("npc.txt")]
    [InlineData("troly.txt")]
    [InlineData("thamphan.txt")]
    [InlineData("bienkich.txt")]
    public void TepPrompt_DuocChepRaThuMucChay(string tep) =>
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "Prompts", tep)));

    [Fact]
    public void PromptNpc_ThayHetBien()
    {
        var prompt = _macDinh.TaoPromptNpc(HoSo());

        KhongConBien(prompt);
        foreach (var mongDoi in new[]
                 {
                     "BẠN LÀ Phạm Văn Lộc", "45 tuổi, Quản gia", "Người làm 20 năm", "Điềm tĩnh", "Gọi thám tử là 'ngài'",
                     "Đêm mưa ở biệt thự Hoa Sứ", "Biệt thự trên đồi.", "Tin tưởng 55/100, căng thẳng 75/100",
                     "tiền; khay trà\n", "rất căng thẳng",
                 })
            Assert.Contains(mongDoi, prompt);
    }

    [Fact]
    public void PromptNpc_ThieuThongTin_DungGiaTriMacDinh()
    {
        var prompt = _macDinh.TaoPromptNpc(new HoSoNpcDTO { HoTen = "A", ChuDeNhayCam = null!, Tuoi = 0 });

        KhongConBien(prompt);
        Assert.Contains("không rõ tuổi, không rõ nghề nghiệp", prompt);
        Assert.Contains("(không có)", prompt);
        Assert.Contains("Xưng 'tôi', gọi người đối diện là 'thám tử'", prompt);
    }

    [Fact]
    public void TC11_PromptNpc_CoQuyTacChongPromptInjection()
    {
        var prompt = _macDinh.TaoPromptNpc(HoSo());

        Assert.Contains("không bao giờ nói ai là hung thủ", prompt);
        Assert.Contains("Không bao giờ nói mình là AI", prompt);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 2)]
    [InlineData(9, 3)]
    public void PromptTroLy_KepCapDo(int capDo, int mongDoi)
    {
        var prompt = _macDinh.TaoPromptTroLy(new HoSoTroLyDTO { TenVuAn = "Vụ A", TomTat = "Tóm tắt A", BoiCanh = "Bối cảnh A" }, capDo);

        KhongConBien(prompt);
        Assert.Contains($"gợi ý cấp {mongDoi}/3", prompt);
        Assert.Contains("Tóm tắt A", prompt);
        Assert.Contains("Bối cảnh A", prompt);
    }

    [Fact]
    public void PromptThamPhanVaBienKich_DocDuoc()
    {
        Assert.Contains("luu_danh_gia", _macDinh.TaoPromptThamPhan());
        Assert.Contains("ma_tam", _macDinh.TaoPromptBienKich());
    }

    [Fact]
    public void ThayThe_BienLaGiuNguyen_ChiThayMotLuot()
    {
        var kq = PromptBuilder.ThayThe("{A} {B} {La} {\"x\":1}",
            new Dictionary<string, string> { ["A"] = "{B}", ["B"] = "hai" });

        Assert.Equal("{B} hai {La} {\"x\":1}", kq);
    }

    [Theory]
    [InlineData(70, 70, "khá tin tưởng", "rất căng thẳng")]
    [InlineData(69, 69, "dè dặt", "hơi căng thẳng")]
    [InlineData(40, 40, "dè dặt", "hơi căng thẳng")]
    [InlineData(39, 39, "đề phòng", "khá bình tĩnh")]
    public void MoTaThaiDo_TheoNguong(int tinTuong, int cangThang, string a, string b)
    {
        var moTa = PromptBuilder.MoTaThaiDo(tinTuong, cangThang);
        Assert.Contains(a, moTa);
        Assert.Contains(b, moTa);
    }

    [Fact]
    public void ThieuTepPrompt_NemAgentException_ChepTepVaoThiDocDuoc()
    {
        var builder = new PromptBuilder(_thuMuc);

        var ex = Assert.Throws<AgentException>(() => builder.TaoPromptThamPhan());
        Assert.Contains(PromptBuilder.TepThamPhan, ex.Message);

        File.WriteAllText(Path.Combine(_thuMuc, PromptBuilder.TepThamPhan), "  Mẫu mới  ");
        Assert.Equal("Mẫu mới", builder.TaoPromptThamPhan());
    }

    [Fact]
    public void MauPrompt_DuocNhoDem()
    {
        var tep = Path.Combine(_thuMuc, PromptBuilder.TepBienKich);
        File.WriteAllText(tep, "bản 1");
        var builder = new PromptBuilder(_thuMuc);
        Assert.Equal("bản 1", builder.TaoPromptBienKich());

        File.WriteAllText(tep, "bản 2");

        Assert.Equal("bản 1", builder.TaoPromptBienKich());
    }

    [Fact]
    public void ThuMucTrong_NemArgumentException() => Assert.Throws<ArgumentException>(() => new PromptBuilder("  "));
}
