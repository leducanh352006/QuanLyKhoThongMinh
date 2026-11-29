using QuanLyKho.Web.Areas.XuatKho.Services;
using static QuanLyKho.Web.Areas.XuatKho.Services.QuyTacG1;

namespace QuanLyKho.Tests;

/// <summary>Kiểm thử quy tắc chọn lô, ô của gợi ý G1 (FEFO, FIFO theo ngày nhập thật, ít điểm dừng), không cần SQL Server.</summary>
public class QuyTacG1Tests
{
    private static readonly DateOnly HomNay = new(2026, 11, 20);
    private static readonly DateTime Ngay = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void LoHetHanSomLayTruoc_DuNgayNhapMuonHon()
    {
        var (phan, thieu) = Chon(5, [
            new UngVien(1, 10, 5, HomNay.AddDays(60), Ngay),
            new UngVien(2, 11, 5, HomNay.AddDays(10), Ngay.AddDays(20)),
        ]);
        Assert.Equal(0, thieu);
        Assert.Equal(2, Assert.Single(phan).MaLo);
    }

    [Fact]
    public void KhongHanDung_LoNhapTruocLayTruoc_KhongTheoMaLo()
    {
        // Lô 9 có mã lớn hơn nhưng nhập sớm hơn lô 3: phải lấy lô 9 trước.
        var (phan, _) = Chon(4, [
            new UngVien(3, 10, 4, null, Ngay.AddDays(5)),
            new UngVien(9, 11, 4, null, Ngay),
        ]);
        Assert.Equal(9, Assert.Single(phan).MaLo);
    }

    [Fact]
    public void LoChuaCoNgayNhap_XepSauLoCoNgayNhap()
    {
        var (phan, _) = Chon(4, [
            new UngVien(1, 10, 4, null, null),
            new UngVien(2, 11, 4, null, Ngay),
        ]);
        Assert.Equal(2, Assert.Single(phan).MaLo);
    }

    [Fact]
    public void MotLoNhieuO_CoODu_ChonOVuaDuNhoNhat()
    {
        // Cần 6: ô 12 (có 6) vừa đủ, lấy sạch ô; không chọn ô 11 (có 50) dù nhiều hàng hơn.
        var (phan, _) = Chon(6, [
            new UngVien(1, 10, 3, null, Ngay),
            new UngVien(1, 11, 50, null, Ngay),
            new UngVien(1, 12, 6, null, Ngay),
        ]);
        var x = Assert.Single(phan);
        Assert.Equal((1, 12, 6), x);
    }

    [Fact]
    public void MotLoNhieuO_KhongODu_LayONhieuNhatTruoc_ItDiemDung()
    {
        // Cần 9: không ô nào đủ; lấy ô 11 (7) rồi ô 10 (vừa đủ 2 còn lại, nhỏ hơn ô 12) thay vì đi cả ba ô.
        var (phan, thieu) = Chon(9, [
            new UngVien(1, 10, 2, null, Ngay),
            new UngVien(1, 11, 7, null, Ngay),
            new UngVien(1, 12, 5, null, Ngay),
        ]);
        Assert.Equal(0, thieu);
        Assert.Equal(new[] { (1, 11, 7), (1, 10, 2) }, phan.ToArray());
    }

    [Fact]
    public void KhongDuHang_TraSoThieu_KhongVuotKhaDung()
    {
        var (phan, thieu) = Chon(10, [new UngVien(1, 10, 4, null, Ngay), new UngVien(2, 10, 0, null, Ngay)]);
        Assert.Equal(6, thieu);
        Assert.Equal(4, phan.Sum(x => x.SoLuong));
    }
}
