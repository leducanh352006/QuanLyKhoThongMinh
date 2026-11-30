using Microsoft.EntityFrameworkCore;
using QuanLyKho.Web.Areas.NhapKho.Models;
using QuanLyKho.Web.Areas.XuatKho.Controllers;
using QuanLyKho.Web.Areas.XuatKho.Models;
using QuanLyKho.Web.Data;
using HangTra = QuanLyKho.Web.Areas.XuatKho.Controllers.PhieuXuatController.HangTraDuoc;

namespace QuanLyKho.Tests;

/// <summary>
/// Phiếu xuất loại Trả lại hàng mua: chọn mặt hàng là hệ thống tự chọn phiếu nhập gốc còn hàng không đạt chờ trả
/// (rồi điền kho xuất và nơi nhận là nhà cung cấp của phiếu đó).
/// </summary>
public class TraHangTuChonPhieuNhapTests
{
    // ---- Chọn phiếu nhập gốc, không cần SQL Server ----

    private static readonly HangTra[] Hang =
    [
        new(MaPN: 20, MaBT: 1, ConLai: 2),
        new(MaPN: 15, MaBT: 1, ConLai: 5),
        new(MaPN: 15, MaBT: 2, ConLai: 1),
        new(MaPN: 10, MaBT: 3, ConLai: 4),
    ];

    [Fact]
    public void MotMatHang_ChonPhieuMoiNhat() => Assert.Equal(20, PhieuXuatController.ChonPhieuNhapGoc(Hang, [1]));

    [Fact]
    public void NhieuMatHang_ChonPhieuCoDuTatCa() => Assert.Equal(15, PhieuXuatController.ChonPhieuNhapGoc(Hang, [1, 2]));

    [Fact]
    public void KhongPhieuNaoDuTatCa_LayPhieuCuaMatHangDau() => Assert.Equal(20, PhieuXuatController.ChonPhieuNhapGoc(Hang, [1, 3]));

    [Fact]
    public void MatHangKhongCoHangKhongDat_KhongChon() => Assert.Null(PhieuXuatController.ChonPhieuNhapGoc(Hang, [9]));

    [Fact]
    public void ChuaChonMatHang_KhongChon() => Assert.Null(PhieuXuatController.ChonPhieuNhapGoc(Hang, [0]));

    // ---- Tính hàng còn trả được trên SQL Server (giao dịch không commit) ----

    [CanSqlServerFact]
    public async Task LayHangTraDuoc_TruPhanDaTra_BoPhieuHuyVaPhieuDangSua()
    {
        var tuyChon = new DbContextOptionsBuilder<KhoDbContext>().UseSqlServer(Environment.GetEnvironmentVariable(CanSqlServerFactAttribute.BienMoiTruong)).Options;
        await using var db = new KhoDbContext(tuyChon);
        await using var giaoDich = await db.Database.BeginTransactionAsync();   // không commit: hủy hết khi kết thúc

        var maKho = await db.Kho.Select(k => k.MaKho).FirstAsync();
        var maNCC = await db.NhaCungCap.Select(n => n.MaNCC).FirstAsync();
        var maBT = await db.BienThe.OrderBy(b => b.MaBT).Select(b => b.MaBT).Take(2).ToListAsync();
        var maND = await db.NguoiDung.Select(n => n.MaND).FirstAsync();
        var g = Guid.NewGuid().ToString("N")[..8];

        // Phiếu nhập: mặt hàng 1 có 5 không đạt (10 nhận, 5 đạt), mặt hàng 2 đạt hết.
        var pn = new PhieuNhap
        {
            SoPhieu = "T" + g, MaKho = maKho, MaNCC = maNCC, MaNguoiLap = maND, TrangThai = PhieuNhap.DaKiemTra,
            ChiTiet =
            {
                new ChiTietPhieuNhap { MaBT = maBT[0], SLDuKien = 10, SLThucNhan = 10, SLDat = 5 },
                new ChiTietPhieuNhap { MaBT = maBT[1], SLDuKien = 3, SLThucNhan = 3, SLDat = 3 },
            },
        };
        db.PhieuNhap.Add(pn);
        await db.SaveChangesAsync();

        PhieuXuat PhieuTra(int soLuong, string trangThai) => new()
        {
            SoPhieu = "T" + Guid.NewGuid().ToString("N")[..12], LoaiPhieu = PhieuXuat.TraLaiHangMua, MaKho = maKho, MaPNGoc = pn.MaPN,
            MaNguoiLap = maND, TrangThai = trangThai, ChiTiet = { new ChiTietPhieuXuat { MaBT = maBT[0], SoLuong = soLuong } },
        };
        var daTra = PhieuTra(2, PhieuXuat.Nhap);
        var daHuy = PhieuTra(3, PhieuXuat.DaHuy);
        db.PhieuXuat.AddRange(daTra, daHuy);
        await db.SaveChangesAsync();

        var hang = (await PhieuXuatController.LayHangTraDuoc(db)).Where(h => h.MaPN == pn.MaPN).ToList();
        var dong = Assert.Single(hang);                       // mặt hàng 2 đạt hết nên không có
        Assert.Equal(maBT[0], dong.MaBT);
        Assert.Equal(3, dong.ConLai);                         // 5 không đạt - 2 đã trả; phiếu đã hủy không tính

        // Đang sửa chính phiếu trả 2 cái: không tự trừ phần của mình.
        var khiSua = (await PhieuXuatController.LayHangTraDuoc(db, daTra.MaPX)).Single(h => h.MaPN == pn.MaPN);
        Assert.Equal(5, khiSua.ConLai);
    }
}
