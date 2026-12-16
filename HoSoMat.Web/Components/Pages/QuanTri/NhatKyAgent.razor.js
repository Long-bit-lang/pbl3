// Mũi tên lên/xuống, Home, End trên nút của một dòng: trang chuyển dòng chọn rồi đặt tiêu điểm vào dòng mới (trình duyệt
// tự cuộn tới dòng đó khi cần). Chặn việc khung bảng tự cuộn thêm một nấc theo phím: mỗi nấc (40px) dài hơn một dòng nên
// dòng đang chọn trôi dần lên rồi khuất sau đầu bảng.
export function chanCuonKhiChuyenDong(khung) {
    khung.addEventListener('keydown', e => {
        if (!e.altKey && !e.ctrlKey && !e.metaKey && ['ArrowUp', 'ArrowDown', 'Home', 'End'].includes(e.key)
            && e.target.closest?.('.nut-chon-dong')) {
            e.preventDefault();
        }
    });
}
