using HoSoMat.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoSoMat.DAL.Configurations;

/// <summary>
/// View vw_BangXepHang (entity không khóa, chỉ đọc). View được tạo bằng SQL riêng
/// (<see cref="SqlScripts"/>) trong migration / bộ khởi tạo, EF không tạo bảng cho nó.
/// </summary>
public class BangXepHangConfiguration : CauHinhThucTheCoSo<BangXepHang>
{
    public BangXepHangConfiguration(bool laSqlServer) : base(laSqlServer) { }

    public override void Configure(EntityTypeBuilder<BangXepHang> builder)
    {
        builder.HasNoKey();
        builder.ToView("vw_BangXepHang");
    }
}
