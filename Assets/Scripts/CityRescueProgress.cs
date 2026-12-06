using UnityEngine;

/// <summary>
/// Persists player mission records (stars, best scores, completions) across play sessions via PlayerPrefs
/// and provides the structured 4-topic Life-Skills Handbook data for the Start Menu.
/// </summary>
public static class CityRescueProgress
{
    public readonly struct MissionRecord
    {
        public readonly int CompletedCount;
        public readonly int BestScore;
        public readonly int BestStars;

        public bool HasCompleted => CompletedCount > 0;

        public MissionRecord(int completedCount, int bestScore, int bestStars)
        {
            CompletedCount = completedCount;
            BestScore = bestScore;
            BestStars = bestStars;
        }
    }

    public sealed class HandbookEntry
    {
        public RescueScenarioKind Kind;
        public string TabLabel;
        public string Hotline;
        public string FullTitle;
        public Color AccentColor;
        public string[] Tips;
    }

    private const string KeyPrefix = "DuongSong_Rec_";

    public const int TotalScenarioCount = 7;
    public const int MaxTotalStars = TotalScenarioCount * 3;

    public static readonly HandbookEntry[] HandbookEntries =
    {
        new HandbookEntry
        {
            Kind = RescueScenarioKind.BuildingFire,
            TabLabel = "PCCC 114",
            Hotline = "GỌI KHẨN CẤP: 114",
            FullTitle = "KỸ NĂNG THOÁT HIỂM & PCCC NHÀ CAO TẦNG",
            AccentColor = new Color(0.92f, 0.28f, 0.16f, 1f),
            Tips = new[]
            {
                "Báo động cháy & gọi ngay 114; giữ bình tĩnh, khoanh vùng và không để người dân đứng sát hiện trường.",
                "Thoát nạn bằng thang bộ (tuyệt đối không đi thang máy), cúi thấp người sát mặt sàn và dùng khăn ẩm che mũi miệng lọc khói.",
                "Không tạt nước vào đám cháy thiết bị điện khi chưa ngắt cầu dao; luôn giữ lối thông thoáng cho xe cứu hỏa 114.",
                "Đưa người hít phải khói ra nơi thoáng khí, kiểm tra hô hấp và hỗ trợ sơ cứu ban đầu trong khi chờ y tế."
            }
        },
        new HandbookEntry
        {
            Kind = RescueScenarioKind.TrafficAccident,
            TabLabel = "TAI NẠN",
            Hotline = "GỌI KHẨN CẤP: 115 / 113",
            FullTitle = "KỸ NĂNG XỬ LÝ & SƠ CỨU TAI NẠN GIAO THÔNG",
            AccentColor = new Color(0.96f, 0.56f, 0.14f, 1f),
            Tips = RescueScenarioLibrary.TrafficAccident.KnowledgeTips
        },
        new HandbookEntry
        {
            Kind = RescueScenarioKind.LostChild,
            TabLabel = "TRẺ LẠC",
            Hotline = "BẢO VỆ TRẺ EM: 111 / 113",
            FullTitle = "KỸ NĂNG HỖ TRỢ TRẺ EM BỊ LẠC NƠI CÔNG CỘNG",
            AccentColor = new Color(0.18f, 0.72f, 0.36f, 1f),
            Tips = RescueScenarioLibrary.LostChild.KnowledgeTips
        },
        new HandbookEntry
        {
            Kind = RescueScenarioKind.ElectricalHazard,
            TabLabel = "ĐIỆN",
            Hotline = "ĐIỆN LỰC / CỨU HỘ: 114",
            FullTitle = "KỸ NĂNG PHÒNG TRÁNH & XỬ LÝ SỰ CỐ ĐIỆN",
            AccentColor = new Color(0.18f, 0.62f, 0.94f, 1f),
            Tips = RescueScenarioLibrary.ElectricalHazard.KnowledgeTips
        },
        new HandbookEntry
        {
            Kind = RescueScenarioKind.DrowningRescue,
            TabLabel = "ĐUỐI NƯỚC",
            Hotline = "CỨU HỘ / Y TẾ: 114 / 115",
            FullTitle = "KỸ NĂNG PHÒNG CHỐNG & CỨU ĐUỐI AN TOÀN",
            AccentColor = new Color(0.08f, 0.68f, 0.80f, 1f),
            Tips = RescueScenarioLibrary.DrowningRescue.KnowledgeTips
        },
        new HandbookEntry
        {
            Kind = RescueScenarioKind.FloodEvacuation,
            TabLabel = "NGẬP LỤT",
            Hotline = "CỨU NẠN MÙA LŨ: 114",
            FullTitle = "KỸ NĂNG AN TOÀN & SƠ TÁN KHU DÂN CƯ NGẬP LỤT",
            AccentColor = new Color(0.24f, 0.48f, 0.84f, 1f),
            Tips = RescueScenarioLibrary.FloodEvacuation.KnowledgeTips
        },
        new HandbookEntry
        {
            Kind = RescueScenarioKind.ConstructionTrapped,
            TabLabel = "CÔNG TRÌNH",
            Hotline = "CNCH / CẤP CỨU: 114 / 115",
            FullTitle = "KỸ NĂNG CỨU NẠN MẮC KẸT SẬP CÔNG TRÌNH",
            AccentColor = new Color(0.86f, 0.50f, 0.14f, 1f),
            Tips = RescueScenarioLibrary.ConstructionTrapped.KnowledgeTips
        }
    };

    public static void RecordMission(RescueScenarioKind kind, bool succeeded, int score, int stars)
    {
        if (!succeeded) return;
        MissionRecord prev = GetRecord(kind);
        int keyId = (int)kind;
        PlayerPrefs.SetInt(KeyPrefix + keyId + "_Count", prev.CompletedCount + 1);
        PlayerPrefs.SetInt(KeyPrefix + keyId + "_Score", Mathf.Max(prev.BestScore, Mathf.Clamp(score, 0, 100)));
        PlayerPrefs.SetInt(KeyPrefix + keyId + "_Stars", Mathf.Max(prev.BestStars, Mathf.Clamp(stars, 0, 3)));
        PlayerPrefs.Save();
    }

    public static MissionRecord GetRecord(RescueScenarioKind kind)
    {
        int keyId = (int)kind;
        int count = PlayerPrefs.GetInt(KeyPrefix + keyId + "_Count", 0);
        int score = PlayerPrefs.GetInt(KeyPrefix + keyId + "_Score", 0);
        int stars = PlayerPrefs.GetInt(KeyPrefix + keyId + "_Stars", 0);
        return new MissionRecord(count, score, stars);
    }

    public static int GetCompletedScenarioTypesCount()
    {
        int total = 0;
        for (int i = 0; i < TotalScenarioCount; i++)
        {
            if (GetRecord((RescueScenarioKind)i).HasCompleted) total++;
        }
        return total;
    }

    public static int GetTotalStarsEarned()
    {
        int total = 0;
        for (int i = 0; i < TotalScenarioCount; i++)
        {
            total += GetRecord((RescueScenarioKind)i).BestStars;
        }
        return total;
    }

    public static int GetAverageBestScore()
    {
        int completed = 0;
        int sum = 0;
        for (int i = 0; i < TotalScenarioCount; i++)
        {
            MissionRecord rec = GetRecord((RescueScenarioKind)i);
            if (rec.HasCompleted)
            {
                completed++;
                sum += rec.BestScore;
            }
        }
        return completed > 0 ? Mathf.RoundToInt(sum / (float)completed) : 0;
    }

    public static string GetVolunteerRankTitle()
    {
        int stars = GetTotalStarsEarned();
        int done = GetCompletedScenarioTypesCount();
        if (done >= TotalScenarioCount && stars >= 17) return "ANH HÙNG ĐƯỜNG SỐNG";
        if (stars >= 13) return "CHỈ HUY CỨU HỘ CỘNG ĐỒNG";
        if (stars >= 8) return "ĐỘI VIÊN ỨNG CỨU NHANH";
        if (stars >= 4) return "CỘNG TÁC VIÊN CỨU HỘ";
        return "TÌNH NGUYỆN VIÊN TẬP SỰ";
    }

    public static void ResetAllProgress()
    {
        for (int i = 0; i < TotalScenarioCount; i++)
        {
            PlayerPrefs.DeleteKey(KeyPrefix + i + "_Count");
            PlayerPrefs.DeleteKey(KeyPrefix + i + "_Score");
            PlayerPrefs.DeleteKey(KeyPrefix + i + "_Stars");
        }
        PlayerPrefs.Save();
    }
}
