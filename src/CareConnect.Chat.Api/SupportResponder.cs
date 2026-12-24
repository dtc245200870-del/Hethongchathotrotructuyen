using System.Globalization;
using System.Text;

namespace CareConnect.Chat.Api;

public static class SupportResponder
{
    public static string CreateReply(string message)
    {
        return CreateReply(message, null);
    }

    public static string CreateReply(string message, string? subject)
    {
        var normalized = RemoveDiacritics(message).ToLowerInvariant();
        var isTechnical = subject?.Contains("Kỹ thuật", StringComparison.OrdinalIgnoreCase) == true
            || ContainsAny(normalized, "loi", "khong hoat dong", "khong dang nhap", "su co", "ky thuat");

        if (isTechnical)
        {
            if (ContainsAny(normalized, "xin chao", "chao ban", "hello", "hi"))
            {
                return "Xin chào bạn! Mình là kỹ thuật viên CareConnect. Bạn mô tả lỗi hoặc thao tác đang gặp vấn đề để mình hỗ trợ cụ thể nhé.";
            }

            if (ContainsAny(normalized, "cam on", "cảm ơn"))
            {
                return "Rất vui được hỗ trợ bạn! Nếu lỗi còn xảy ra, hãy gửi thêm ảnh màn hình hoặc nội dung thông báo lỗi nhé.";
            }

            if (ContainsAny(normalized, "tai lai", "refresh", "cache", "bo nho dem"))
            {
                return "Bạn thử tải lại trang bằng Ctrl+F5, đăng xuất rồi đăng nhập lại. Sau đó gửi cho mình kết quả hoặc nội dung lỗi hiển thị.";
            }

            return "Mình đã tiếp nhận vấn đề kỹ thuật. Bạn vui lòng gửi thiết bị/trình duyệt đang dùng, thao tác gặp lỗi và nội dung thông báo lỗi để mình kiểm tra.";
        }

        if (ContainsAny(normalized, "xin chao", "chao ban", "hello", "hi"))
        {
            return "Xin chào bạn! Mình có thể hỗ trợ tra cứu đơn hàng, giao hàng, đổi địa chỉ hoặc hướng dẫn kỹ thuật. Bạn cần hỗ trợ vấn đề nào?";
        }

        if (ContainsAny(normalized, "cam on", "cảm ơn"))
        {
            return "Rất vui được hỗ trợ bạn! Nếu còn câu hỏi nào, cứ nhắn tại đây nhé.";
        }

        if (ContainsAny(normalized, "don hang", "ma don", "tinh trang don", "tra cuu don"))
        {
            if (normalized.Contains("cc2024568", StringComparison.Ordinal))
            {
                return "Đơn hàng #CC2024568 đã được xác nhận và đang được đóng gói. Dự kiến giao trong ngày mai.";
            }

            return "Mình có thể tra cứu ngay. Bạn gửi giúp mã đơn hàng nhé (ví dụ: #CC2024568).";
        }

        if (ContainsAny(normalized, "giao hang", "van chuyen", "bao lau nhan", "khi nao nhan"))
        {
            return normalized.Contains("cc2024568", StringComparison.Ordinal)
                ? "Đơn hàng #CC2024568 đang được đóng gói và dự kiến giao trong ngày mai."
                : "Bạn gửi mã đơn hàng để mình kiểm tra tình trạng và thời gian giao dự kiến nhé.";
        }

        if (ContainsAny(normalized, "doi dia chi", "sua dia chi", "thay doi dia chi"))
        {
            return "Mình sẽ kiểm tra giúp bạn. Vui lòng gửi mã đơn hàng và địa chỉ mới; nếu đơn chưa bàn giao cho đơn vị vận chuyển, địa chỉ có thể được cập nhật.";
        }

        if (ContainsAny(normalized, "loi", "khong hoat dong", "khong dang nhap", "su co", "ky thuat"))
        {
            return "Bạn thử tải lại trang và kiểm tra kết nối mạng giúp mình. Nếu vẫn gặp lỗi, gửi nội dung lỗi hoặc thao tác đang thực hiện để mình hướng dẫn cụ thể hơn.";
        }

        return "Mình đã nhận câu hỏi và sẽ hỗ trợ ngay. Hiện mình có thể tra cứu đơn hàng, thời gian giao, đổi địa chỉ hoặc hướng dẫn xử lý lỗi kỹ thuật. Bạn cho mình thêm chi tiết nếu câu hỏi thuộc nội dung khác nhé.";
    }

    private static bool ContainsAny(string text, params string[] terms) =>
        terms.Any(text.Contains);

    private static string RemoveDiacritics(string value)
    {
        var normalized = value
            .Replace('đ', 'd')
            .Replace('Đ', 'D')
            .Normalize(NormalizationForm.FormD);
        var result = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                result.Append(character);
            }
        }

        return result.ToString().Normalize(NormalizationForm.FormC);
    }
}
