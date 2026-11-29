using Microsoft.EntityFrameworkCore;
using QuanLyKho.Web.Areas.HangHoa.Services;
using QuanLyKho.Web.Areas.HeThong.Services;
using QuanLyKho.Web.Data;

namespace QuanLyKho.Tests;

/// <summary>Nhập nhiều sản phẩm từ file CSV hoặc bảng dán từ Excel (NhapSanPhamService).</summary>
public class NhapSanPhamTests
{
    // ---- Đọc bảng, không cần SQL Server ----

    [Fact]
    public void DocBang_DanTuExcel_PhanCachTab()
    {
        var b = NhapSanPhamService.DocBang("Tên sản phẩm\tMã vạch\r\nÁo\t123\r\n");
        Assert.Equal(2, b.Count);
        Assert.Equal(new[] { "Áo", "123" }, b[1]);
    }

    [Fact]
    public void DocBang_CsvChamPhay_CoNhayKep_VaBom()
    {
        var b = NhapSanPhamService.DocBang("﻿Tên;Thuộc tính\n\"Áo; sơ mi\";\"Size \"\"M\"\"\"\n\n");
        Assert.Equal(2, b.Count);
        Assert.Equal("Áo; sơ mi", b[1][0]);
        Assert.Equal("Size \"M\"", b[1][1]);
    }

    [Fact]
    public void DocBang_CsvDauPhay() => Assert.Equal(new[] { "a", "0,25" }, NhapSanPhamService.DocBang("x,y\na,\"0,25\"")[1]);

    [Theory]
    [InlineData("Khối lượng (kg)", "khoiluong")]
    [InlineData("Tên sản phẩm", "tensp")]
    [InlineData("ĐƠN VỊ TÍNH", "donvitinh")]
    [InlineData("Mã vạch", "mavach")]
    public void ChuanTieuDe_BoDauVaNgoac(string vao, string ra) => Assert.Equal(ra, NhapSanPhamService.ChuanTieuDe(vao));

    [Theory]
    [InlineData("0,25", 0.25)]
    [InlineData("0.25", 0.25)]
    [InlineData("1.200,5", 1200.5)]
    [InlineData("1,200.5", 1200.5)]
    public void DocSo_KieuVietVaKieuAnh(string vao, double ra)
    {
        Assert.True(NhapSanPhamService.DocSo(vao, out var so));
        Assert.Equal((decimal)ra, so);
    }

    [Theory]
    [InlineData("có", true)]
    [InlineData("Không", false)]
    [InlineData("", false)]
    [InlineData("x", true)]
    [InlineData("hmm", null)]
    public void DocCoKhong(string vao, bool? ra) => Assert.Equal(ra, NhapSanPhamService.DocCoKhong(vao));

    [Fact]
    public void FileMau_DocLaiDuocDuCot()
    {
        var vanBan = System.Text.Encoding.UTF8.GetString(NhapSanPhamService.FileMau());
        var b = NhapSanPhamService.DocBang(vanBan);
        Assert.Equal(3, b.Count);
        Assert.All(b, h => Assert.Equal(NhapSanPhamService.Cot.Length, h.Length));
    }

    // ---- Kiểm tra và ghi trên SQL Server (giao dịch không commit) ----

    private static async Task DungAsync(Func<KhoDbContext, NhapSanPhamService, Task> chay)
    {
        var tuyChon = new DbContextOptionsBuilder<KhoDbContext>().UseSqlServer(Environment.GetEnvironmentVariable(CanSqlServerFactAttribute.BienMoiTruong)).Options;
        await using var db = new KhoDbContext(tuyChon);
        await using var giaoDich = await db.Database.BeginTransactionAsync();   // không commit: hủy hết khi kết thúc
        await chay(db, new NhapSanPhamService(db, new AuditService(new EfNhatKyStore(db), TimeProvider.System)));
    }

    private const string TieuDe = "Tên sản phẩm,Danh mục,Đơn vị tính,Có hạn dùng,Thuộc tính,Mã vạch,Dài (cm),Rộng (cm),Cao (cm),Khối lượng (kg),Nhà cung cấp\n";

    [CanSqlServerFact]
    public async Task Ghi_TaoSanPhamBienTheDanhMucVaNoiNhaCungCap() => await DungAsync(async (db, nhap) =>
    {
        var g = Guid.NewGuid().ToString("N")[..8];
        var ncc = await db.NhaCungCap.Select(n => n.TenNCC).FirstAsync();
        var vanBan = TieuDe +
            $"SP thử {g},DM thử {g},cái,không,Size M,T{g}1,30,25,3,\"0,25\",{ncc}\n" +
            $"SP thử {g},DM thử {g},cái,không,Size L,T{g}2,32,26,3,\"0,28\",{ncc}\n";

        var kq = await nhap.Ghi(vanBan, maNguoiThucHien: 1);

        Assert.True(kq.DaGhi, string.Join("; ", kq.LoiChung.Concat(kq.Dong.SelectMany(d => d.Loi))));
        Assert.Equal(2, kq.SoBienTheDaThem);
        Assert.Equal(1, kq.SoSanPhamMoi);
        var sp = await db.SanPham.SingleAsync(s => s.TenSP == $"SP thử {g}");
        Assert.Equal(2, await db.BienThe.CountAsync(b => b.MaSP == sp.MaSP));
        Assert.True(await db.DanhMuc.AnyAsync(d => d.TenDM == $"DM thử {g}"));
        Assert.True(await db.NhaCungCapSanPham.AnyAsync(x => x.MaSP == sp.MaSP));

        // Nhập lại đúng file đó: mã vạch đã có nên bỏ qua hết, không tạo trùng.
        var lai = await nhap.KiemTra(vanBan);
        Assert.All(lai.Dong, d => Assert.True(d.BoQua));
        Assert.False(lai.CoTheGhi);
    });

    [CanSqlServerFact]
    public async Task Ghi_MotDongLoi_KhongGhiGi() => await DungAsync(async (db, nhap) =>
    {
        var g = Guid.NewGuid().ToString("N")[..8];
        var vanBan = TieuDe +
            $"SP thử {g},DM thử {g},cái,không,Size M,T{g}1,30,25,3,0.25,\n" +
            $"SP thử {g},DM thử {g},cái,không,Size L,T{g}1,0,25,3,0.25,Không có công ty này\n";

        var kq = await nhap.Ghi(vanBan, maNguoiThucHien: 1);

        Assert.False(kq.DaGhi);
        var loi = Assert.Single(kq.Dong, d => !d.HopLe).Loi;
        Assert.Contains(loi, l => l.Contains("trùng với dòng 2"));
        Assert.Contains(loi, l => l.StartsWith("Dài"));
        Assert.Contains(loi, l => l.Contains("Không có nhà cung cấp"));
        Assert.False(await db.SanPham.AnyAsync(s => s.TenSP == $"SP thử {g}"));
    });
}
