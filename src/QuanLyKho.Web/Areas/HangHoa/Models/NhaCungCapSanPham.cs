using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace QuanLyKho.Web.Areas.HangHoa.Models;

/// <summary>
/// Sản phẩm mà một nhà cung cấp cung cấp. Phiếu nhập chỉ cho chọn mặt hàng (biến thể) thuộc sản phẩm của nhà cung cấp đã chọn.
/// Quan hệ nhiều-nhiều: một sản phẩm có thể lấy từ nhiều nhà cung cấp. Quản lý ở màn hình Nhà cung cấp → Mặt hàng cung cấp.
/// </summary>
public class NhaCungCapSanPham
{
    public int MaNCC { get; set; }

    public int MaSP { get; set; }
}

public sealed class NhaCungCapSanPhamConfiguration : IEntityTypeConfiguration<NhaCungCapSanPham>
{
    public void Configure(EntityTypeBuilder<NhaCungCapSanPham> b)
    {
        b.ToTable("NhaCungCapSanPham");
        b.HasKey(x => new { x.MaNCC, x.MaSP });
        b.HasIndex(x => x.MaSP);
        b.HasOne<NhaCungCap>().WithMany().HasForeignKey(x => x.MaNCC).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<SanPham>().WithMany().HasForeignKey(x => x.MaSP).OnDelete(DeleteBehavior.Cascade);
    }
}
