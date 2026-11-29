using QuanLyKho.Web.Areas.HeThong.Services;
using static QuanLyKho.Web.Areas.NhapKho.Services.QuyTacG2;

namespace QuanLyKho.Tests;

/// <summary>Kiểm thử phần nâng cấp G2 (xếp theo tốc độ bán ABC, tránh trộn lô khác hạn) và trang hiệu quả gợi ý, không cần SQL Server.</summary>
public class GoiYG2TocDoTests
{
    private const decimal TheTich1 = 10m, Khoi1 = 1m;
    private static readonly IReadOnlyDictionary<int, (decimal TheTich, decimal Khoi)> ChuaDung = new Dictionary<int, (decimal, decimal)>();

    private static OUngVien O(int ma, double gan, bool tronHan = false, decimal theTich = 100) =>
        new(ma, "Ô " + ma, theTich, 100, gan, 0, null, tronHan);

    [Fact]
    public void PhanNhomABC_TheoTyLeCongDonXuat()
    {
        // Tổng 100: biến thể 1 (70) vào A; biến thể 2 (20) đưa cộng dồn từ 70 % lên 90 % nên vẫn A; 3 (6) vào B; 4 (4) vào C; 5 không xuất.
        var nhom = PhanNhomABC(new Dictionary<int, int> { [1] = 70, [2] = 20, [3] = 6, [4] = 4, [5] = 0 });
        Assert.Equal('A', nhom[1]);
        Assert.Equal('A', nhom[2]);
        Assert.Equal('B', nhom[3]);
        Assert.Equal('C', nhom[4]);
        Assert.False(nhom.ContainsKey(5));
    }

    [Theory]
    [InlineData('A', 1.0)]
    [InlineData('B', 0.5)]
    [InlineData('C', 0.0)]
    [InlineData(null, 1.0)]   // hàng mới chưa có lịch sử: ưu tiên gần như trước
    public void TocDo_TheoNhom(char? nhom, double r) => Assert.Equal(r, TocDo(nhom));

    [Fact]
    public void HangBanChay_ChonOGan_HangBanCham_ChonOXa()
    {
        var o = new[] { O(1, gan: 0.9), O(2, gan: 0.1) };
        Assert.Equal(1, PhanBo(5, TheTich1, Khoi1, o, ChuaDung, tocDo: TocDo('A'))!.Single().O.MaViTri);
        Assert.Equal(2, PhanBo(5, TheTich1, Khoi1, o, ChuaDung, tocDo: TocDo('C'))!.Single().O.MaViTri);
    }

    [Fact]
    public void TranhTronHan_ConOKhac_KhongChonOTronHan()
    {
        // Ô 1 gần hơn nhưng đang chứa lô khác hạn: chọn ô 2.
        var kq = PhanBoTranhTronHan(5, TheTich1, Khoi1, [O(1, 0.9, tronHan: true), O(2, 0.2)], ChuaDung);
        Assert.Equal(2, kq!.Single().O.MaViTri);
    }

    [Fact]
    public void TranhTronHan_OKhacKhongDuCho_VanXepDuocVaoOTronHan()
    {
        // Ô 2 chỉ nhận 3 (30 cm³), cần 8: phải dùng cả ô 1 dù trộn hạn.
        var kq = PhanBoTranhTronHan(8, TheTich1, Khoi1, [O(1, 0.9, tronHan: true), O(2, 0.2, theTich: 30)], ChuaDung);
        Assert.NotNull(kq);
        Assert.Equal(8, kq!.Sum(x => x.SoLuong));
        Assert.Contains(kq, x => x.O.TronHan);
    }

    [Fact]
    public void LyDo_DuMoiPhan_KhongVuot500KyTu()
    {
        // Khung gợi ý từ chối lý do dài hơn 500 ký tự: đủ cả nhóm bán, ô tránh trộn hạn, kích thước và tên hàng dài vẫn phải lọt.
        var o = new OUngVien(1, "Ô A1-01 kệ hàng mỹ phẩm tầng 3", 182_892m, 108.08m, 0.2, 1.0, "100×60×50 cm");
        var lyDo = QuanLyKho.Web.Areas.NhapKho.Services.GoiYG2Service.TaoLyDoGoiY(new PhanXep(o, 19, 0.23, TocDo('C')),
            new string('K', 120), "30×25×3 cm", 182_892m, 108.08m,
            "nhóm C (xuất 0 trong 30 ngày), để ô xa, nhường ô gần cho hàng bán chạy", soOTranhTronHan: 3);
        Assert.True(lyDo.Length <= 500, $"Lý do dài {lyDo.Length} ký tự");
        Assert.StartsWith("Điểm S =", lyDo);
    }

    [Fact]
    public void HieuQua_TinhTyLeGiuNguyenSuaTuChoiVaDongGocGiuLai()
    {
        var goiY = new List<(int, string)> { (1, "Đã duyệt"), (2, "Đã sửa và duyệt"), (3, "Từ chối"), (4, "Chờ duyệt") };
        var dong = new List<HieuQuaGoiY.Dong>
        {
            new(1, 7, 1, 10, 5, false), new(1, 7, 1, 11, 2, false),
            // Gợi ý 2: hai dòng gốc, bản sửa giữ dòng đầu, đổi ô dòng sau.
            new(2, 7, 1, 10, 3, false), new(2, 7, 1, 12, 4, false),
            new(2, 7, 1, 10, 3, true), new(2, 7, 1, 13, 4, true),
            new(3, 7, 1, 10, 1, false),
        };
        var t = HieuQuaGoiY.Tinh("G1", goiY, dong);
        Assert.Equal((4, 1, 1, 1, 1), (t.Tong, t.ChoDuyet, t.GiuNguyen, t.DaSua, t.TuChoi));
        Assert.Equal(1.0 / 3, t.TyLeGiuNguyen!.Value, 9);
        Assert.Equal(2.0 / 3, t.TyLeChapNhan!.Value, 9);
        Assert.Equal(0.5, t.TyLeDongGocGiuLai);
        Assert.Equal(2.0, t.SoOTrungBinh);   // gợi ý 1: ô 10, 11; gợi ý 2 (bản sửa): ô 10, 13
    }
}
