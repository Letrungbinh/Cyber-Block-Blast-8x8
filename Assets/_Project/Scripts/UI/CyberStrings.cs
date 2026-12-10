namespace CyberBlockBlast.UI
{
    /// <summary>
    /// Centralized Vietnamese UI strings for Cyber Block Blast 8x8.
    /// Rendered cleanly via <see cref="CyberVietnameseFontProvider"/> Dynamic SDF font.
    /// </summary>
    public static class CyberStrings
    {
        // Header & HUD
        public const string GameTitleInline = "CYBER BLOCK BLAST 8×8";
        public const string ScoreCaption = "ĐIỂM SỐ";
        public const string BestCaption = "KỶ LỤC";
        public const string Top10Button = "TOP 10";
        public const string RotateSkillLabel = "XOAY 90°";
        public const string RerollSkillLabel = "ĐỔI KHAY";
        public const string BombSkillLabel = "BOM 3×3";
        public const string BombCancelLabel = "HỦY BOM";
        public const string PointsSuffix = "{0} Đ";
        public const string ComboBadgeFormat = "COMBO ×{0}";

        // Floating Gameplay Popups
        public const string AllClear = "QUÉT SẠCH BÀN!";
        public const string RowClear1 = "ĂN HÀNG NGANG!";
        public const string RowClear2 = "ĂN 2 HÀNG NGANG!";
        public const string RowClear3 = "ĂN 3 HÀNG NGANG!";
        public const string ColClear1 = "ĂN CỘT DỌC!";
        public const string ColClear2 = "ĂN 2 CỘT DỌC!";
        public const string ColClear3 = "ĂN 3 CỘT DỌC!";
        public const string CrossClearFormat = "ĂN CHÉO! ({0} HÀNG)";
        public const string ComboCrossFormat = "COMBO ×{0}  ĂN CHÉO!";
        public const string ComboColFormat = "COMBO ×{0}  CỘT DỌC!";
        public const string ComboRowFormat = "COMBO ×{0}  HÀNG NGANG!";
        public const string BombPrompt = "CHỌN 1 Ô ĐỂ THẢ BOM 3×3!";
        public const string BombBlastFeedback = "BOM NỔ 3×3!";
        public const string RotateFeedback = "XOAY 90°";
        public const string RerollFeedback = "ĐỔI KHAY MỚI";

        // Lobby Screen
        public const string LobbyEditionPill = "PHIÊN BẢN ARCADE 8 × 8";
        public const string LobbyBestCaption = "KỶ LỤC CÁ NHÂN";
        public const string LobbyNameCaption = "TÊN NGƯỜI CHƠI";
        public const string LobbyNamePlaceholder = "Nhập tên của bạn...";
        public const string SaveButton = "LƯU";
        public const string ContinueButtonFormat = "TIẾP TỤC ({0} Đ)";
        public const string PlayNowButton = "CHƠI NGAY";
        public const string NewGameButton = "CHƠI MỚI";
        public const string HowToPlayButton = "HƯỚNG DẪN";
        public const string FooterText = "CYBER BLOCK BLAST  •  UNITY 6 WEBGL";

        public const string Chip1Title = "NGANG & DỌC";
        public const string Chip1Sub = "Xóa trọn 8 ô";
        public const string Chip2Title = "ĂN CHÉO +50";
        public const string Chip2Sub = "Chuỗi Combo 3 lượt";
        public const string Chip3Title = "3 KỸ NĂNG";
        public const string Chip3Sub = "Xoay • Đổi • Bom";

        // How To Play Modal
        public const string RulesTitle = "HƯỚNG DẪN CHƠI";
        public const string Rule1Title = "KÉO THẢ LÊN LƯỚI 8×8";
        public const string Rule1Desc = "Kéo các khối từ khay đáy vào ô trống. Rê khối để xem trước hàng/cột sắp nổ phát sáng.";
        public const string Rule2Title = "ĂN NGANG, DỌC & CHÉO";
        public const string Rule2Desc = "Lấp kín 8 ô ngang hoặc 8 ô dọc để ăn điểm. Ăn đồng thời ngang + dọc thưởng thêm +50 Cross-Clear!";
        public const string Rule3Title = "COMBO 3 LƯỢT & 3 KỸ NĂNG";
        public const string Rule3Desc = "Ăn tiếp trong vòng 3 nước để nhân hệ số Combo. Dùng điểm kích hoạt Xoay 90° (100 Đ), Đổi Khay (150 Đ) và Bom 3×3 (250 Đ).";
        public const string RulesCloseButton = "ĐÃ HIỂU!";

        // Game Over & Leaderboard
        public const string GameOverTitle = "KẾT THÚC";
        public const string GameOverBestPrefix = "KỶ LỤC: ";
        public const string NewBestBadge = "KỶ LỤC MỚI!";
        public const string SubmitScoreButton = "GỬI ĐIỂM";
        public const string PlayAgainButton = "CHƠI LẠI";
        public const string ReturnLobbyButton = "VỀ SẢNH";
        public const string LeaderboardTitle = "BẢNG XẾP HẠNG TOP 10";
        public const string RefreshButton = "TẢI LẠI";
        public const string SaveNameLongButton = "LƯU TÊN";
        public const string EmptyLeaderboardText = "Chưa có điểm nào. Hoàn thành ván chơi để lên Top 1!";
        public const string StatusReady = "SẴN SÀNG TOP 10";
    }
}
