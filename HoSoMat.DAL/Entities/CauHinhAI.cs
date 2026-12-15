namespace HoSoMat.DAL.Entities;

public class CauHinhAI
{
    public int MaCauHinh { get; set; }
    /// <summary>NPC | TroLy | ThamPhan | BienKich (UNIQUE).</summary>
    public string LoaiAgent { get; set; } = "";
    /// <summary>Ollama (mặc định) | Claude.</summary>
    public string NhaCungCap { get; set; } = "Ollama";
    public string Model { get; set; } = "qwen3:8b";
    public int MaxTokens { get; set; } = 1024;
    public int SoLuotToiDaMoiNgay { get; set; } = 200;
    /// <summary>5–600 giây.</summary>
    public int ThoiGianChoGiay { get; set; } = 60;
    public bool BatAI { get; set; } = true;
    public DateTime NgayCapNhat { get; set; } = DateTime.Now;
}
