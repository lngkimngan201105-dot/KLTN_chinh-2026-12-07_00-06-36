using System.Collections.Generic;
using UnityEngine;

public sealed class FireDecisionOption
{
    public readonly string Text;
    public readonly bool IsCorrect;
    public readonly int SafetyPenalty;
    public readonly int DecisionPenalty;
    public readonly float TimePenalty;
    public readonly string Feedback;
    public readonly string MistakeLesson;

    public FireDecisionOption(
        string text,
        bool isCorrect,
        int safetyPenalty,
        int decisionPenalty,
        float timePenalty,
        string feedback,
        string mistakeLesson = null)
    {
        Text = text;
        IsCorrect = isCorrect;
        SafetyPenalty = safetyPenalty;
        DecisionPenalty = decisionPenalty;
        TimePenalty = timePenalty;
        Feedback = feedback;
        MistakeLesson = mistakeLesson;
    }
}

public sealed class FireDecisionStep
{
    public readonly string StepTitle;
    public readonly string Prompt;
    public readonly FireDecisionOption[] Options;

    public FireDecisionStep(string stepTitle, string prompt, FireDecisionOption[] options)
    {
        StepTitle = stepTitle;
        Prompt = prompt;
        Options = options;
    }
}

public sealed class FireMissionSession
{
    public static readonly FireDecisionStep[] Steps =
    {
        new FireDecisionStep(
            "QUYẾT ĐỊNH 1/3 · ĐÁNH GIÁ NGUY HIỂM & BÁO ĐỘNG",
            "Khói lửa đang bốc mạnh từ tầng 3 tòa nhà. Là tình nguyện viên đến đầu tiên, bạn làm gì trước?",
            new[]
            {
                new FireDecisionOption(
                    "Tự lao thẳng vào đám cháy tầng 3 để dập lửa một mình",
                    false, 10, 10, 5f,
                    "NGUY HIỂM! Không có đồ bảo hộ mà tự lao vào vùng khói dày dễ gây ngạt khí độc và mất an toàn (-10 An toàn, -10 Xử lý, -5s).",
                    "Không tự ý lao vào khu vực khói lửa dày đặc khi chưa có trang bị bảo hộ."),
                new FireDecisionOption(
                    "Gọi ngay 114, hô hoán báo cháy và khoanh vùng giữ khoảng cách an toàn",
                    true, 0, 0, 0f,
                    "Chính xác! Bạn đã báo động kịp thời cho 114 và bảo đảm vành đai an toàn trước khi sơ tán."),
                new FireDecisionOption(
                    "Đứng quay video đăng mạng xã hội trước rồi mới gọi cứu hỏa sau",
                    false, 5, 10, 10f,
                    "CHẬM TRỄ! Trì hoãn báo cháy làm mất thời gian vàng khiến đám cháy lan rộng (-5 An toàn, -10 Xử lý, -10s).",
                    "Luôn gọi 114 và báo động ngay lập tức, không đứng quay phim gây chậm trễ cứu hộ.")
            }),
        new FireDecisionStep(
            "QUYẾT ĐỊNH 2/3 · HƯỚNG DẪN NGƯỜI DÂN THOÁT NẠN (4 NGƯỜI)",
            "Có 4 người dân đang hoảng loạn bên trong lối ra tầng trệt với nhiều khói. Bạn hướng dẫn họ thế nào?",
            new[]
            {
                new FireDecisionOption(
                    "Dùng thang bộ, cúi thấp người sát sàn, che mũi miệng bằng khăn ẩm và đi theo lối thoát hiểm",
                    true, 0, 0, 0f,
                    "Chính xác! Không khí sạch nằm sát mặt sàn, khăn ẩm lọc bớt khói độc và thang bộ là lối thoát an toàn."),
                new FireDecisionOption(
                    "Gọi mọi người chạy nhanh vào thang máy để xuống cho kịp",
                    false, 12, 10, 5f,
                    "RẤT NGUY HIỂM! Khi cháy hệ thống điện dễ ngắt, thang máy trở thành bẫy ngạt khói (-12 An toàn, -10 Xử lý, -5s).",
                    "Tuyệt đối không sử dụng thang máy khi xảy ra cháy nổ; luôn đi bằng thang bộ thoát hiểm."),
                new FireDecisionOption(
                    "Bảo mọi người mở toang tất cả cửa để gió thổi tan khói",
                    false, 8, 10, 4f,
                    "KHÔNG PHÙ HỢP! Mở toang cửa cấp thêm oxy khiến ngọn lửa bùng phát dữ dội hơn (-8 An toàn, -10 Xử lý, -4s).",
                    "Tránh mở toang cửa hướng về nguồn cháy vì luồng oxy sẽ làm lửa bùng mạnh và hút khói.")
            }),
        new FireDecisionStep(
            "QUYẾT ĐỊNH 3/3 · HỖ TRỢ SƠ CỨU & PHỐI HỢP XE 114",
            "Người dân đã ra ngoài, tủ điện gần cổng có tia lửa và xe cứu hỏa 114 đang tới. Bạn xử lý ra sao?",
            new[]
            {
                new FireDecisionOption(
                    "Lấy xô nước tạt thẳng vào tủ điện đang chập cháy ở tầng trệt",
                    false, 12, 10, 4f,
                    "NGUY HIỂM ĐIỆN GIẬT! Tạt nước vào đám cháy điện chưa ngắt nguồn có thể gây điện giật chết người (-12 An toàn, -10 Xử lý, -4s).",
                    "Không dùng nước dập đám cháy thiết bị điện khi chưa ngắt cầu dao; dùng bình bột/CO2."),
                new FireDecisionOption(
                    "Để người dân đứng tụ tập ngay trước cổng tòa nhà chờ xem xe cứu hỏa",
                    false, 6, 10, 6f,
                    "CẢN TRỞ CỨU HỘ! Tụ tập trước cổng làm xe 114 khó tiếp cận và dễ gặp mảnh vỡ rơi từ trên cao (-6 An toàn, -10 Xử lý, -6s).",
                    "Giữ lối đi thông thoáng cho xe cứu hỏa và đưa người dân ra xa phạm vi vật rơi."),
                new FireDecisionOption(
                    "Đưa nạn nhân ra khu thoáng khí kiểm tra hô hấp, ngắt nguồn điện nếu an toàn và dẫn đường cho xe 114",
                    true, 0, 0, 0f,
                    "Xuất sắc! Mọi người được sơ tán an toàn và lực lượng PCCC đã tiếp cận dập lửa kịp thời!")
            })
    };

    public static readonly string[] FireSafetyKnowledge =
    {
        "1. Báo động & gọi 114 ngay khi phát hiện cháy; giữ bình tĩnh và khoanh vùng an toàn.",
        "2. Thoát nạn bằng thang bộ (tuyệt đối không đi thang máy), cúi thấp người và che mũi miệng bằng khăn ẩm.",
        "3. Không tạt nước vào đám cháy điện khi chưa ngắt cầu dao; không cản trở lối vào của xe cứu hỏa.",
        "4. Đưa người hít phải khói ra khu vực thoáng khí, kiểm tra hô hấp và hỗ trợ sơ cứu ban đầu."
    };

    private readonly List<string> mistakeLessons = new List<string>();

    public int BuildingId { get; }
    public float TimeLimit { get; }
    public float TimeRemaining { get; private set; }
    public int SafetyScore { get; private set; } = 30;
    public int DecisionScore { get; private set; } = 30;
    public int VictimsTotal => 4;
    public int WrongDecisions { get; private set; }
    public int CurrentStepIndex { get; private set; }
    public bool IsDecisionComplete => CurrentStepIndex >= Steps.Length;
    public bool IsFinished { get; private set; }
    public bool Succeeded { get; private set; }
    public bool IsTimedOut { get; private set; }
    public string LastFeedback { get; private set; } = string.Empty;
    public bool LastChoiceWasCorrect { get; private set; } = true;
    public IReadOnlyList<string> MistakeLessons => mistakeLessons;

    public int VictimsRescued
    {
        get
        {
            if (IsTimedOut) return 0;
            if (WrongDecisions <= 1) return 4;
            if (WrongDecisions <= 3) return 3;
            return 2;
        }
    }

    public int TimeScore => Succeeded
        ? Mathf.Clamp(Mathf.CeilToInt((TimeRemaining / Mathf.Max(1f, TimeLimit)) * 40f), 8, 40)
        : 0;

    public int PreparationBonus { get; private set; }

    public int TotalScore => Succeeded
        ? Mathf.Clamp(SafetyScore + DecisionScore + TimeScore + PreparationBonus, 0, 100)
        : 0;

    public void ApplyPreparationBonus(int points = 5)
    {
        PreparationBonus = Mathf.Clamp(PreparationBonus + Mathf.Max(0, points), 0, 10);
    }

    public int OverallStars
    {
        get
        {
            if (!Succeeded) return 0;
            if (TotalScore >= 85 && VictimsRescued == VictimsTotal) return 3;
            if (TotalScore >= 60) return 2;
            return 1;
        }
    }

    public int SafetyStars => ScoreToFiveStars(SafetyScore, 30f);
    public int DecisionStars => ScoreToFiveStars(DecisionScore, 30f);
    public int TimeStars => ScoreToFiveStars(TimeScore, 40f);

    public FireDecisionStep CurrentStep =>
        CurrentStepIndex >= 0 && CurrentStepIndex < Steps.Length ? Steps[CurrentStepIndex] : null;

    public FireMissionSession(int buildingId, float timeLimitSeconds)
    {
        BuildingId = buildingId;
        TimeLimit = Mathf.Max(30f, timeLimitSeconds);
        TimeRemaining = TimeLimit;
    }

    public bool TickTimer(float deltaTime)
    {
        if (IsFinished) return false;
        TimeRemaining = Mathf.Max(0f, TimeRemaining - deltaTime);
        if (TimeRemaining <= 0f)
        {
            FailTimedOut();
            return true;
        }
        return false;
    }

    public bool SubmitOption(int optionIndex)
    {
        FireDecisionStep step = CurrentStep;
        if (step == null || IsFinished || optionIndex < 0 || optionIndex >= step.Options.Length)
            return false;

        FireDecisionOption option = step.Options[optionIndex];
        LastFeedback = option.Feedback;
        LastChoiceWasCorrect = option.IsCorrect;

        if (!option.IsCorrect)
        {
            WrongDecisions++;
            SafetyScore = Mathf.Max(0, SafetyScore - option.SafetyPenalty);
            DecisionScore = Mathf.Max(0, DecisionScore - option.DecisionPenalty);
            if (option.TimePenalty > 0f)
            {
                TimeRemaining = Mathf.Max(0f, TimeRemaining - option.TimePenalty);
                if (TimeRemaining <= 0f) FailTimedOut();
            }

            if (!string.IsNullOrEmpty(option.MistakeLesson) && !mistakeLessons.Contains(option.MistakeLesson))
            {
                mistakeLessons.Add(option.MistakeLesson);
            }

            return false;
        }

        CurrentStepIndex++;
        return true;
    }

    public void ApplyFireHazardPenalty(int safetyLoss)
    {
        if (IsFinished) return;
        SafetyScore = Mathf.Max(0, SafetyScore - Mathf.Max(1, safetyLoss));
    }

    public void CompleteSuccess()
    {
        if (IsFinished) return;
        IsFinished = true;
        Succeeded = true;
        IsTimedOut = false;
    }

    public void FailTimedOut()
    {
        if (IsFinished) return;
        IsFinished = true;
        Succeeded = false;
        IsTimedOut = true;
        TimeRemaining = 0f;
        LastFeedback = "Hết thời gian xử lý sự cố! Đám cháy đã lan rộng trước khi hoàn tất sơ tán.";
        LastChoiceWasCorrect = false;
    }

    public static string FormatStars(int filled, int total)
    {
        filled = Mathf.Clamp(filled, 0, total);
        return new string('★', filled) + new string('☆', total - filled);
    }

    private static int ScoreToFiveStars(float value, float max)
    {
        if (value <= 0f || max <= 0f) return 0;
        return Mathf.Clamp(Mathf.RoundToInt((value / max) * 5f), 1, 5);
    }
}

public enum RescueScenarioKind
{
    BuildingFire = 0,
    TrafficAccident = 1,
    LostChild = 2,
    ElectricalHazard = 3,
    DrowningRescue = 4,
    FloodEvacuation = 5,
    ConstructionTrapped = 6
}

public sealed class RescueScenarioDefinition
{
    public readonly RescueScenarioKind Kind;
    public readonly string ShortBadge;
    public readonly string DisplayTitle;
    public readonly string KnowledgeHeader;
    public readonly string PromptText;
    public readonly int VictimsTotal;
    public readonly float TimeLimit;
    public readonly FireDecisionStep[] Steps;
    public readonly string[] KnowledgeTips;

    public RescueScenarioDefinition(
        RescueScenarioKind kind,
        string shortBadge,
        string displayTitle,
        string knowledgeHeader,
        string promptText,
        int victimsTotal,
        float timeLimit,
        FireDecisionStep[] steps,
        string[] knowledgeTips)
    {
        Kind = kind;
        ShortBadge = shortBadge;
        DisplayTitle = displayTitle;
        KnowledgeHeader = knowledgeHeader;
        PromptText = promptText;
        VictimsTotal = victimsTotal;
        TimeLimit = timeLimit;
        Steps = steps;
        KnowledgeTips = knowledgeTips;
    }
}

public static class RescueScenarioLibrary
{
    public static readonly RescueScenarioDefinition TrafficAccident = new RescueScenarioDefinition(
        RescueScenarioKind.TrafficAccident,
        "TAI NẠN",
        "TAI NẠN GIAO THÔNG",
        "KIẾN THỨC SƠ CỨU TAI NẠN GIAO THÔNG",
        "[E] Tiếp cận hỗ trợ nạn nhân tai nạn",
        2,
        90f,
        new[]
        {
            new FireDecisionStep(
                "QUYẾT ĐỊNH 1/3 · AN TOÀN HIỆN TRƯỜNG & GỌI 115",
                "Một vụ va chạm xe vừa xảy ra trên đường, có 2 người bị choáng cạnh xe. Bạn cần làm gì đầu tiên?",
                new[]
                {
                    new FireDecisionOption(
                        "Kéo mạnh nạn nhân đang đau lưng ra khỏi xe ngay khi chưa kiểm tra chấn thương",
                        false, 12, 10, 5f,
                        "NGUY HIỂM! Tự ý kéo mạnh người nghi chấn thương cột sống có thể gây liệt vĩnh viễn (-12 An toàn, -10 Xử lý, -5s).",
                        "Không tự ý di chuyển hoặc kéo mạnh nạn nhân nghi chấn thương cổ/cột sống nếu không có nguy cơ cháy nổ."),
                    new FireDecisionOption(
                        "Đặt cọc cảnh báo từ xa, bảo vệ hiện trường khỏi xe khác và gọi ngay cấp cứu 115",
                        true, 0, 0, 0f,
                        "Chính xác! Bạn đã đặt cọc cảnh báo an toàn và điều xe cấp cứu 115 lên đường!"),
                    new FireDecisionOption(
                        "Đứng giữa đường quay clip và gọi người xung quanh tụ tập đông lại xem",
                        false, 6, 10, 8f,
                        "GÂY NGUY HIỂM! Tụ tập chắn đường dễ gây tai nạn dây chuyền và cản trở xe 115 (-6 An toàn, -10 Xử lý, -8s).",
                        "Giữ khoảng trống thông thoáng tại hiện trường, không tụ tập gây cản trở giao thông và xe cấp cứu.")
                }),
            new FireDecisionStep(
                "QUYẾT ĐỊNH 2/3 · SƠ CỨU BAN ĐẦU ĐÚNG KỸ THUẬT",
                "Một nạn nhân tỉnh táo nhưng choáng và bị trầy xước chảy máu ở tay. Bạn xử lý thế nào?",
                new[]
                {
                    new FireDecisionOption(
                        "Kiểm tra ý thức & nhịp thở, giữ nguyên tư thế đầu-cổ, băng ép cầm máu vết thương và trấn an nạn nhân",
                        true, 0, 0, 0f,
                        "Chính xác! Cầm máu bằng băng ép sạch, giữ cố định vùng cổ và trấn an giúp nạn nhân ổn định."),
                    new FireDecisionOption(
                        "Cho nạn nhân đang choáng uống thật nhiều nước ngọt để tỉnh táo lại",
                        false, 10, 10, 4f,
                        "KHÔNG NÊN! Cho người đang choáng/chấn thương uống nước có nguy cơ sặc vào đường thở (-10 An toàn, -10 Xử lý, -4s).",
                        "Không cho nạn nhân tai nạn đang choáng hoặc nghi chấn thương nội tạng ăn uống bất cứ thứ gì."),
                    new FireDecisionOption(
                        "Tự dùng tay nắn mạnh khớp chân tay bị sưng cho thẳng lại",
                        false, 12, 10, 4f,
                        "NGUY HIỂM! Tự nắn xương gãy có thể làm rách mạch máu và tổn thương thần kinh (-12 An toàn, -10 Xử lý, -4s).",
                        "Tuyệt đối không tự bẻ nắn xương khớp gãy; chỉ cố định nhẹ và chờ nhân viên y tế 115.")
                }),
            new FireDecisionStep(
                "QUYẾT ĐỊNH 3/3 · BÀN GIAO CHO ĐỘI Y TẾ 115",
                "Xe cấp cứu 115 đang tiến sát hiện trường. Bước cuối cùng bạn cần làm gì?",
                new[]
                {
                    new FireDecisionOption(
                        "Tự chở nạn nhân đang chấn thương bằng xe máy đi bệnh viện cho nhanh",
                        false, 12, 10, 5f,
                        "RẤT NGUY HIỂM! Chở bằng xe máy không cố định cổ/lưng dễ làm chấn thương nặng hơn (-12 An toàn, -10 Xử lý, -5s).",
                        "Luôn ưu tiên vận chuyển nạn nhân chấn thương bằng xe cứu thương có cáng cố định chuyên dụng."),
                    new FireDecisionOption(
                        "Bỏ đi ngay khi nghe tiếng còi xe cứu thương vì nghĩ đã xong việc",
                        false, 8, 10, 4f,
                        "THIẾU SÓT! Nhân viên y tế cần thông tin ban đầu về tình trạng và thời điểm xảy ra tai nạn (-8 An toàn, -10 Xử lý).",
                        "Ở lại hỗ trợ dẫn đường và cung cấp ngắn gọn tình trạng nạn nhân cho đội cấp cứu 115."),
                    new FireDecisionOption(
                        "Giữ lối thoáng cho xe 115 vào sát hiện trường, báo ngắn gọn tình trạng nạn nhân để bác sĩ tiếp nhận",
                        true, 0, 0, 0f,
                        "Xuất sắc! Đội cấp cứu 115 đã tiếp nhận an toàn cả 2 nạn nhân!")
                })
        },
        new[]
        {
            "1. Đảm bảo an toàn hiện trường trước: đặt vật cảnh báo từ xa và gọi ngay 115 / 113.",
            "2. Không tự ý kéo mạnh hoặc di chuyển người nghi chấn thương cổ/cột sống trừ khi xe có nguy cơ cháy nổ.",
            "3. Kiểm tra hô hấp, băng ép cầm máu vết thương hở; không cho người đang choáng ăn uống hay tự nắn xương.",
            "4. Giữ lối đi thoáng cho xe cấp cứu 115 và bàn giao rõ thông tin sơ cứu ban đầu cho bác sĩ."
        });

    public static readonly RescueScenarioDefinition LostChild = new RescueScenarioDefinition(
        RescueScenarioKind.LostChild,
        "TRẺ LẠC",
        "TRẺ EM BỊ LẠC",
        "KIẾN THỨC HỖ TRỢ TRẺ EM BỊ LẠC",
        "[E] Tiếp cận trấn an & hỗ trợ bé bị lạc",
        1,
        90f,
        new[]
        {
            new FireDecisionStep(
                "QUYẾT ĐỊNH 1/3 · TIẾP CẬN & TRẤN AN TRẺ ĐÚNG CÁCH",
                "Một em nhỏ đang hoảng sợ đứng khóc một mình gần đài phun nước. Bạn tiếp cận bé thế nào?",
                new[]
                {
                    new FireDecisionOption(
                        "Quát lớn hỏi tại sao không đi theo bố mẹ để bé tỉnh táo lại",
                        false, 8, 10, 5f,
                        "PHẢN TÁC DỤNG! Quát mắng khiến trẻ hoảng sợ hơn, thậm chí chạy vọt ra đường lớn (-8 An toàn, -10 Xử lý, -5s).",
                        "Luôn giữ giọng nói nhẹ nhàng, không quát mắng khiến trẻ bị lạc hoảng loạn bỏ chạy."),
                    new FireDecisionOption(
                        "Hạ người ngang tầm mắt, giữ khoảng cách thân thiện, nhẹ nhàng giới thiệu và trấn an bé bình tĩnh",
                        true, 0, 0, 0f,
                        "Chính xác! Bé đã bình tĩnh hơn, tin tưởng và bắt đầu nhớ lại thông tin của mẹ!"),
                    new FireDecisionOption(
                        "Nắm chặt tay kéo bé đi ngay sang khu phố khác mà không giải thích gì",
                        false, 10, 10, 5f,
                        "KHÔNG AN TOÀN! Kéo mạnh khiến trẻ sợ bị bắt cóc và làm phụ huynh đang tìm quanh đó mất dấu (-10 An toàn, -10 Xử lý).",
                        "Không tự ý kéo trẻ đi xa khu vực ban đầu; giải thích rõ ràng và giữ vị trí dễ quan sát.")
                }),
            new FireDecisionStep(
                "QUYẾT ĐỊNH 2/3 · THU THẬP THÔNG TIN & CHỌN ĐIỂM CHỜ AN TOÀN",
                "Bé đã bớt khóc và nhớ tên mẹ. Bạn làm gì tiếp theo để tìm người thân an toàn nhất?",
                new[]
                {
                    new FireDecisionOption(
                        "Hỏi tên bé, số điện thoại người thân, đứng chờ tại khu vực công cộng sáng rõ đông người và báo bảo vệ/công an",
                        true, 0, 0, 0f,
                        "Chính xác! Bạn đã liên hệ được phụ huynh và đưa bé về điểm hẹn an toàn ngay quảng trường!"),
                    new FireDecisionOption(
                        "Giao ngay bé cho một người lạ đi ngang tự nhận 'quen bố mẹ cháu' mà không kiểm chứng",
                        false, 15, 12, 5f,
                        "RẤT NGUY HIỂM! Giao trẻ cho người chưa xác minh tiềm ẩn nguy cơ xâm hại/bắt cóc (-15 An toàn, -12 Xử lý).",
                        "Tuyệt đối không giao trẻ cho người lạ tự nhận quen biết khi chưa có xác minh từ công an/phụ huynh."),
                    new FireDecisionOption(
                        "Chỉ đường để bé tự đi bộ dọc theo đường lớn tìm về nhà",
                        false, 12, 10, 6f,
                        "NGUY HIỂM! Để trẻ nhỏ tự đi dọc đường đông xe dễ gặp tai nạn và lạc xa hơn (-12 An toàn, -10 Xử lý).",
                        "Luôn ở cạnh giám sát trẻ tại khu vực công cộng an toàn cho tới khi bàn giao hợp pháp.")
                }),
            new FireDecisionStep(
                "QUYẾT ĐỊNH 3/3 · XÁC MINH & BÀN GIAO AN TOÀN",
                "Một người lớn hớt hải chạy tới nhận là phụ huynh của bé. Bạn cần làm gì trước khi bàn giao?",
                new[]
                {
                    new FireDecisionOption(
                        "Đăng ảnh cận mặt kèm địa chỉ nhà chi tiết của bé công khai lên mạng xã hội",
                        false, 8, 10, 4f,
                        "THIẾU AN TOÀN THÔNG TIN! Công khai địa chỉ và hình ảnh nhạy cảm của trẻ dễ bị kẻ xấu lợi dụng (-8 An toàn, -10 Xử lý).",
                        "Bảo vệ quyền riêng tư của trẻ: ưu tiên báo bảo vệ/công an địa phương thay vì lộ địa chỉ nhà lên mạng."),
                    new FireDecisionOption(
                        "Bàn giao ngay mà không cần kiểm tra xem bé có nhận ra người đó hay không",
                        false, 12, 10, 4f,
                        "CHỦ QUAN! Luôn phải kiểm tra phản ứng tự nhiên của trẻ và đối chiếu thông tin phụ huynh (-12 An toàn, -10 Xử lý).",
                        "Luôn xác minh giấy tờ/thông tin khớp với bé và quan sát phản ứng nhận diện của bé trước khi bàn giao."),
                    new FireDecisionOption(
                        "Xác minh thông tin phụ huynh khớp với lời bé, quan sát bé nhận ra người thân rồi mới bàn giao an toàn",
                        true, 0, 0, 0f,
                        "Tuyệt vời! Bé đã chạy ùa về vòng tay phụ huynh an toàn!")
                })
        },
        new[]
        {
            "1. Tiếp cận nhẹ nhàng ngang tầm mắt để trấn an trẻ bình tĩnh, tránh khiến trẻ sợ hãi bỏ chạy.",
            "2. Giữ trẻ tại nơi công cộng sáng rõ, dễ quan sát; hỏi tên bé và số điện thoại/đặc điểm phụ huynh.",
            "3. Báo ngay cho bảo vệ khu vực hoặc công an phường; tuyệt đối không giao trẻ cho người lạ chưa xác minh.",
            "4. Kiểm tra thông tin phụ huynh và phản ứng nhận diện tự nhiên của trẻ trước khi bàn giao."
        });

    public static readonly RescueScenarioDefinition ElectricalHazard = new RescueScenarioDefinition(
        RescueScenarioKind.ElectricalHazard,
        "SỰ CỐ ĐIỆN",
        "SỰ CỐ ĐIỆN NGUY HIỂM",
        "KIẾN THỨC AN TOÀN ĐIỆN & SƠ CỨU",
        "[E] Xử lý khẩn cấp sự cố chập điện",
        2,
        90f,
        new[]
        {
            new FireDecisionStep(
                "QUYẾT ĐỊNH 1/3 · GIỮ KHOẢNG CÁCH & CẢNH BÁO NGUY HIỂM",
                "Tủ điện ven đường đang phóng tia lửa xanh và có dây điện rơi xuống đất gần 2 người dân. Bạn làm gì trước?",
                new[]
                {
                    new FireDecisionOption(
                        "Chạy lại dùng tay trần kéo sợi dây điện đang đánh lửa ra khỏi vỉa hè",
                        false, 15, 12, 5f,
                        "NGUY HIỂM CHẾT NGƯỜI! Chạm trực tiếp vào dây điện rò sẽ bị điện giật ngay lập tức (-15 An toàn, -12 Xử lý).",
                        "Tuyệt đối không chạm tay trần vào dây điện rơi hoặc thiết bị đang rò/phóng tia lửa."),
                    new FireDecisionOption(
                        "Lấy xô nước tạt thẳng vào tủ điện đang phóng tia lửa để dập nhanh",
                        false, 15, 12, 5f,
                        "CỰC KỲ NGUY HIỂM! Nước dẫn điện gây phóng điện lan rộng và giật người đứng gần (-15 An toàn, -12 Xử lý).",
                        "Không bao giờ tạt nước vào sự cố điện khi chưa cắt hoàn toàn nguồn cấp."),
                    new FireDecisionOption(
                        "Giữ khoảng cách an toàn, hô lớn yêu cầu 2 người dân lùi xa ngay và dựng rào cảnh báo quanh tủ điện",
                        true, 0, 0, 0f,
                        "Chính xác! Người dân đã lùi ra xa an toàn và khu vực nguy hiểm đã được khoanh vùng!")
                }),
            new FireDecisionStep(
                "QUYẾT ĐỊNH 2/3 · CẮT NGUỒN ĐIỆN AN TOÀN & BÁO ĐIỆN LỰC",
                "Khu vực đã được cảnh báo nhưng tủ điện vẫn đánh lửa. Bạn xử lý nguồn điện thế nào?",
                new[]
                {
                    new FireDecisionOption(
                        "Gọi điện lực (1900) / 114 báo ngay vị trí sự cố và chỉ ngắt cầu dao tổng bằng vật cách điện khô nếu ở ngoài vùng nguy hiểm",
                        true, 0, 0, 0f,
                        "Chính xác! Nguồn điện đã được cô lập an toàn, tia lửa điện đã ngắt hoàn toàn!"),
                    new FireDecisionOption(
                        "Dùng thanh sắt dài chọc vào cầu dao trong tủ điện khi tay đang ướt",
                        false, 15, 10, 5f,
                        "NGUY HIỂM ĐIỆN GIẬT! Kim loại và nước đều dẫn điện mạnh (-15 An toàn, -10 Xử lý, -5s).",
                        "Chỉ thao tác cầu dao bằng vật cách điện khô (gỗ khô, nhựa khô) khi đứng trên nền khô ráo."),
                    new FireDecisionOption(
                        "Bước băng qua vũng nước cạnh dây điện đứt để kiểm tra xem còn điện không",
                        false, 12, 10, 5f,
                        "RẤT NGUY HIỂM! Điện áp bước trên mặt đất ẩm quanh dây đứt có thể gây giật chết người (-12 An toàn, -10 Xử lý).",
                        "Tránh xa mặt đất ẩm ướt quanh dây điện rơi ít nhất 10m để phòng điện áp bước.")
                }),
            new FireDecisionStep(
                "QUYẾT ĐỊNH 3/3 · KIỂM TRA NẠN NHÂN & BÀN GIAO KỸ THUẬT",
                "Nguồn điện đã ngắt và xe cứu hộ đang tới gần. Bước cuối cùng bạn làm gì?",
                new[]
                {
                    new FireDecisionOption(
                        "Cho mọi người đi ngang qua khu vực dây đứt luôn để đỡ kẹt vỉa hè",
                        false, 10, 10, 4f,
                        "CHƯA AN TOÀN! Dây có thể còn điện tích hoặc đóng điện lại bất ngờ trước khi điện lực kiểm tra (-10 An toàn, -10 Xử lý).",
                        "Chỉ cho phép lưu thông trở lại khi nhân viên điện lực xác nhận hiện trường đã an toàn."),
                    new FireDecisionOption(
                        "Kiểm tra tình trạng hô hấp của người bị choáng, giữ hiện trường thông thoáng và bàn giao cho đội kỹ thuật/115",
                        true, 0, 0, 0f,
                        "Xuất sắc! Hiện trường sự cố điện đã được bàn giao an toàn cho lực lượng chuyên môn!"),
                    new FireDecisionOption(
                        "Tự nối lại dây điện bị đứt bằng băng dính thường trước khi đội điện lực tới",
                        false, 12, 10, 4f,
                        "NGUY HIỂM! Không tự ý sửa chữa lưới điện công cộng vì có thể gây chập cháy tái phát (-12 An toàn, -10 Xử lý).",
                        "Không tự ý đấu nối dây điện công cộng; để nhân viên điện lực có thiết bị chuyên dụng xử lý.")
                })
        },
        new[]
        {
            "1. Giữ khoảng cách an toàn tối thiểu 5–10m với dây điện rơi và tủ điện đang phóng tia lửa.",
            "2. Tuyệt đối không chạm tay trần, không dùng kim loại và không tạt nước vào đám cháy/sự cố điện.",
            "3. Gọi ngay Điện lực / 114; chỉ tiếp cận hỗ trợ nạn nhân sau khi chắc chắn nguồn điện đã được cắt.",
            "4. Kiểm tra hô hấp/nhịp tim nạn nhân điện giật, gọi 115 và giữ nguyên vành đai an toàn cho đội kỹ thuật."
        });

    public static readonly RescueScenarioDefinition DrowningRescue = new RescueScenarioDefinition(
        RescueScenarioKind.DrowningRescue,
        "ĐUỐI NƯỚC",
        "CỨU NGƯỜI ĐUỐI NƯỚC",
        "KIẾN THỨC PHÒNG CHỐNG & SƠ CỨU ĐUỐI NƯỚC",
        "[E] Hỗ trợ cứu nạn nhân đang đuối nước",
        2,
        90f,
        new[]
        {
            new FireDecisionStep(
                "QUYẾT ĐỊNH 1/3 · BÌNH TĨNH BÁO ĐỘNG & ĐẢM BẢO AN TOÀN",
                "Có người bị trượt chân xuống vùng nước sâu ngoài cầu gỗ, đang hoảng loạn vùng vẫy kêu cứu. Bạn làm gì đầu tiên?",
                new[]
                {
                    new FireDecisionOption(
                        "Nhảy ngay xuống hồ nước sâu bơi ra kéo trực tiếp bằng tay không dù chưa qua huấn luyện cứu hộ",
                        false, 14, 10, 5f,
                        "CỰC KỲ NGUY HIỂM! Nạn nhân đang hoảng loạn có thể ghì chặt kéo cả người cứu chìm theo (-14 An toàn, -10 Xử lý, -5s).",
                        "Tuyệt đối không nhảy xuống nước sâu cứu trực tiếp khi không có kỹ năng và thiết bị cứu đuối chuyên dụng."),
                    new FireDecisionOption(
                        "Hô hoán lớn gọi người xung quanh + gọi 114/115, giữ vị trí vững trên bờ và tìm ngay phao/sào dài",
                        true, 0, 0, 0f,
                        "Chính xác! Bạn đã báo động kịp thời cho mọi người xung quanh và giữ vững nguyên tắc cứu đuối an toàn từ trên bờ!"),
                    new FireDecisionOption(
                        "Đứng im nhìn chờ nạn nhân tự bơi vào bờ rồi mới gọi điện báo sau",
                        false, 8, 10, 10f,
                        "QUÁ CHẬM TRỄ! Đuối nước chỉ mất 1–2 phút là gây ngạt nguy hiểm tính mạng (-8 An toàn, -10 Xử lý, -10s).",
                        "Cần hô hoán cầu cứu và triển khai vật nổi/sào cứu hộ ngay lập tức khi phát hiện người đuối nước.")
                }),
            new FireDecisionStep(
                "QUYẾT ĐỊNH 2/3 · KỸ THUẬT CỨU ĐUỐI GIÁN TIẾP TỪ TRÊN BỜ",
                "Nạn nhân đang đuối sức cách mũi cầu gỗ vài mét. Bạn đưa nạn nhân vào bờ bằng cách nào an toàn nhất?",
                new[]
                {
                    new FireDecisionOption(
                        "Hạ thấp trọng tâm trên cầu gỗ, ném phao cứu sinh có dây hoặc đưa sào dài cho nạn nhân bám rồi kéo từ từ vào bờ",
                        true, 0, 0, 0f,
                        "Tuyệt vời! Phao cứu sinh đã tới tay nạn nhân và bạn đang kéo họ an toàn vào sát cầu gỗ!"),
                    new FireDecisionOption(
                        "Đứng sát mép trơn trượt nghiêng hẳn người vươn tay trực tiếp kéo cổ tay nạn nhân",
                        false, 12, 10, 4f,
                        "NGUY HIỂM! Đứng sát mép cầu không có điểm tựa rất dễ bị nạn nhân hoảng loạn kéo tụt xuống nước (-12 An toàn, -10 Xử lý).",
                        "Luôn hạ thấp trọng tâm hoặc nằm sấp bám chắc trên bờ khi đưa sào/ném phao cứu đuối gián tiếp."),
                    new FireDecisionOption(
                        "Ném các vật nặng xuống nước để nạn nhân đạp chân lên",
                        false, 8, 10, 5f,
                        "SAI KỸ THUẬT! Vật nặng chìm ngay lập tức và có thể rơi trúng đầu gây chấn thương nạn nhân (-8 An toàn, -10 Xử lý).",
                        "Chỉ ném vật nổi (phao cứu sinh, can nhựa rỗng buộc dây, ván gỗ) cách nạn nhân một khoảng vừa tầm với.")
                }),
            new FireDecisionStep(
                "QUYẾT ĐỊNH 3/3 · SƠ CỨU ĐÚNG CHUẨN Y TẾ TRÊN BỜ",
                "Nạn nhân đã được kéo lên bờ an toàn nhưng mệt lả, ho sặc nước và xe 115 đang tới. Bạn sơ cứu thế nào?",
                new[]
                {
                    new FireDecisionOption(
                        "Vác dốc ngược nạn nhân lên vai rồi chạy vòng quanh cầu gỗ để 'xóc nước' ra ngoài",
                        false, 12, 10, 5f,
                        "SAI LẦM NGUY HIỂM! Dốc ngược chạy xóc nước làm mất thời gian vàng cấp cứu hô hấp và gây sặc phổi nặng hơn (-12 An toàn, -10 Xử lý).",
                        "Tuyệt đối KHÔNG dốc ngược nạn nhân chạy xóc nước; hành động này phản khoa học và làm trễ cấp cứu."),
                    new FireDecisionOption(
                        "Đặt nạn nhân nằm nghiêng an toàn, nới lỏng quần áo, kiểm tra nhịp thở (CPR nếu ngừng thở), giữ ấm và bàn giao 115",
                        true, 0, 0, 0f,
                        "Xuất sắc! Bạn đã sơ cứu đúng chuẩn y tế, giữ ấm ổn định và bàn giao nạn nhân cho đội cấp cứu 115!"),
                    new FireDecisionOption(
                        "Cho nạn nhân uống thật nhiều nước lạnh ngay lập tức rồi để tự đi bộ về nhà",
                        false, 8, 10, 4f,
                        "KHÔNG AN TOÀN! Nạn nhân đuối nước cần được theo dõi y tế đề phòng phù phổi thứ phát (-8 An toàn, -10 Xử lý).",
                        "Mọi trường hợp suýt đuối nước đều cần giữ ấm, nằm nghiêng an toàn và được nhân viên y tế 115 kiểm tra.")
                })
        },
        new[]
        {
            "1. Hô hoán gọi trợ giúp & gọi 114/115 ngay; tuyệt đối KHÔNG nhảy xuống nước sâu cứu trực tiếp nếu thiếu kỹ năng.",
            "2. Áp dụng cứu đuối gián tiếp từ trên bờ: hạ thấp trọng tâm, ném phao/can nhựa có dây hoặc đưa sào dài kéo vào bờ.",
            "3. KHÔNG vác dốc ngược nạn nhân chạy xóc nước vì làm chậm cấp cứu hô hấp và tăng nguy cơ sặc dịch.",
            "4. Đặt nằm nghiêng an toàn, kiểm tra hô hấp (ép tim – thổi ngạt CPR nếu ngừng thở), giữ ấm và bàn giao 115."
        });

    public static readonly RescueScenarioDefinition FloodEvacuation = new RescueScenarioDefinition(
        RescueScenarioKind.FloodEvacuation,
        "NGẬP LỤT",
        "SƠ TÁN KHU DÂN CƯ NGẬP LỤT",
        "KIẾN THỨC AN TOÀN & SƠ TÁN MÙA MƯA LŨ",
        "[E] Hỗ trợ sơ tán người dân vùng ngập lụt",
        2,
        95f,
        new[]
        {
            new FireDecisionStep(
                "QUYẾT ĐỊNH 1/3 · CẢNH BÁO HỐ GA & PHÒNG RÒ ĐIỆN KHI NGẬP",
                "Mưa lớn khiến nước dâng nhanh ngập khu phố, nắp hố ga giữa đường bị bật tạo xoáy nước gần cột điện. Bạn xử lý gì trước?",
                new[]
                {
                    new FireDecisionOption(
                        "Lội thẳng băng qua dòng nước xoáy giữa đường để chạy cho nhanh tới chỗ xe chết máy",
                        false, 14, 10, 5f,
                        "CỰC KỲ NGUY HIỂM! Hố ga mất nắp dưới nước đục có thể cuốn trôi người và nguy cơ rò điện rất cao (-14 An toàn, -10 Xử lý).",
                        "Không bao giờ lội qua vùng nước ngập đục có dòng xoáy, hố ga mất nắp hoặc gần cột/tủ điện."),
                    new FireDecisionOption(
                        "Ngắt cầu dao điện khu vực thấp, đặt cọc cảnh báo quanh hố ga xoáy & cột điện ngập nước, chỉ đi theo vỉa hè cao",
                        true, 0, 0, 0f,
                        "Chính xác! Khu vực hố ga xoáy đã được đánh dấu cảnh báo rõ ràng và nguồn điện thấp đã được kiểm soát!"),
                    new FireDecisionOption(
                        "Khởi động lại chiếc ô tô đang ngập nước nửa bánh để cố lái băng qua đoạn ngập",
                        false, 10, 10, 5f,
                        "NGUY HIỂM! Khởi động xe ngập nước gây thủy kích, chết máy giữa dòng và dễ bị nước lũ cuốn trôi (-10 An toàn, -10 Xử lý).",
                        "Tuyệt đối không cố lái xe băng qua đường ngập sâu hoặc dòng nước đang chảy xiết.")
                }),
            new FireDecisionStep(
                "QUYẾT ĐỊNH 2/3 · SƠ TÁN NGƯỜI DÂN LÊN ĐIỂM TẬP KẾT CAO RÁO",
                "Có 2 người dân đang mắc kẹt bên vỉa hè ngập gần chiếc xe chết máy. Bạn hướng dẫn họ sơ tán thế nào?",
                new[]
                {
                    new FireDecisionOption(
                        "Mặc áo phao, dùng gậy dò đường và dây nối bám theo tuyến vỉa hè cao di chuyển an toàn lên Bãi tập kết khô ráo",
                        true, 0, 0, 0f,
                        "Chính xác! Hai người dân đã mặc áo phao và di chuyển an toàn theo tuyến cao lên Bãi tập kết!"),
                    new FireDecisionOption(
                        "Bảo mọi người lội ngược về tầng trệt nhà ngập sâu để lấy thêm đồ đạc cồng kềnh",
                        false, 12, 10, 6f,
                        "RẤT NGUY HIỂM! Nước lũ dâng nhanh có thể cô lập người ở tầng thấp; tính mạng luôn là ưu tiên số một (-12 An toàn, -10 Xử lý).",
                        "Ưu tiên sơ tán người tới nơi cao ráo trước, không quay lại vùng ngập sâu để vớt tài sản cồng kềnh."),
                    new FireDecisionOption(
                        "Bơi tự do băng ngang lòng đường ngập mà không cần áo phao hay gậy dò đường",
                        false, 12, 10, 5f,
                        "NGUY HIỂM! Dưới nước lũ có nhiều mảnh vỡ sắc nhọn, vật cản ngầm và dòng chảy xiết (-12 An toàn, -10 Xử lý).",
                        "Khi bắt buộc di chuyển ở vùng ngập nông phải mặc áo phao, mang giày kín và dùng gậy dò từng bước.")
                }),
            new FireDecisionStep(
                "QUYẾT ĐỊNH 3/3 · ỔN ĐỊNH NƠI TRÁNH TRÚ & PHỐI HỢP CỨU HỘ 114",
                "Người dân đã lên Bãi tập kết cao ráo nhưng trời vẫn mưa lớn. Bước cuối cùng bạn làm gì?",
                new[]
                {
                    new FireDecisionOption(
                        "Dùng nước mưa đọng dưới đường ngập cho người dân uống tạm vì đang khát",
                        false, 10, 10, 4f,
                        "MẤT AN TOÀN VỆ SINH! Nước lũ lẫn rác thải và vi khuẩn gây bệnh đường ruột/nhiễm trùng nặng (-10 An toàn, -10 Xử lý).",
                        "Chỉ sử dụng nước đóng chai sạch hoặc nước đun sôi trong tình huống mưa lũ, tuyệt đối không uống nước ngập."),
                    new FireDecisionOption(
                        "Điểm danh đủ người, giữ ấm bằng áo khô, dùng đèn pin phát tín hiệu và phối hợp xe cứu hộ 114 di chuyển an toàn",
                        true, 0, 0, 0f,
                        "Xuất sắc! Toàn bộ người dân đã được giữ ấm an toàn và đội xe cứu hộ chuyên dụng 114 đã tiếp cận đón dân!"),
                    new FireDecisionOption(
                        "Tách lẻ từng người tự đi bộ ra khỏi khu vực ngay trong cơn mưa dông lớn",
                        false, 8, 10, 5f,
                        "KHÔNG AN TOÀN! Tách nhóm trong mưa lũ dễ bị lạc, hạ thân nhiệt và gặp tai nạn trên đường ngập (-8 An toàn, -10 Xử lý).",
                        "Ở yên tại điểm tập kết cao ráo theo nhóm, giữ liên lạc và chờ lực lượng cứu hộ chuyên dụng hướng dẫn.")
                })
        },
        new[]
        {
            "1. Ngắt ngay cầu dao điện tầng thấp khi nước bắt đầu tràn vào; tránh xa cột điện, tủ điện và hố ga mất nắp.",
            "2. Không lái xe hoặc lội bộ băng qua dòng nước ngập chảy xiết; luôn di chuyển theo tuyến cao có gậy dò & áo phao.",
            "3. Ưu tiên sơ tán người già, trẻ nhỏ lên điểm tập kết khô ráo; không quay lại vùng ngập sâu lấy tài sản.",
            "4. Giữ ấm, chỉ dùng nước sạch đóng chai, bật đèn pin ra tín hiệu và phối hợp cùng đội cứu nạn 114."
        });

    public static readonly RescueScenarioDefinition ConstructionTrapped = new RescueScenarioDefinition(
        RescueScenarioKind.ConstructionTrapped,
        "CÔNG TRÌNH",
        "GIẢI CỨU MẮC KẸT CÔNG TRÌNH",
        "KIẾN THỨC AN TOÀN & CỨU HỘ SẬP CÔNG TRÌNH",
        "[E] Hỗ trợ cứu nạn nhân mắc kẹt giàn giáo sập",
        2,
        95f,
        new[]
        {
            new FireDecisionStep(
                "QUYẾT ĐỊNH 1/3 · KHOANH VÙNG CHỐNG SẬP THỨ CẤP & GỌI 114/115",
                "Một mảng giàn giáo vừa đổ sập tạo đám bụi lớn, có công nhân bị mắc kẹt dưới thanh dầm nghiêng. Bạn làm gì đầu tiên?",
                new[]
                {
                    new FireDecisionOption(
                        "Tự chạy xộc thẳng vào dưới khối giàn giáo đang rung lắc mà không đội mũ bảo hộ để kéo dầm sắt lên ngay",
                        false, 14, 10, 5f,
                        "RẤT NGUY HIỂM! Tự ý kéo dầm nặng không chèn chống có thể làm sập thứ cấp đè nặng hơn lên cả hai người (-14 An toàn, -10 Xử lý).",
                        "Tuyệt đối không tự ý rút thanh dầm/vật nặng khi chưa gia cố vì dễ gây sập thứ cấp nguy hiểm."),
                    new FireDecisionOption(
                        "Tắt máy phát điện công trường, đặt rào cảnh báo ngăn người vào vùng vật rơi và gọi ngay CNCH 114 + Cấp cứu 115",
                        true, 0, 0, 0f,
                        "Chính xác! Nguồn điện máy phát đã ngắt, vành đai công trường đã được khoanh vùng và đội CNCH 114 đang tới!"),
                    new FireDecisionOption(
                        "Gọi thêm nhiều người hiếu kỳ chạy vào vây kín quanh đống gạch đổ để chụp ảnh",
                        false, 8, 10, 6f,
                        "NGUY HIỂM! Rung động và đám đông dưới giàn giáo yếu dễ gây vật rơi trúng người và cản xe cứu hộ (-8 An toàn, -10 Xử lý).",
                        "Giải tán người không có nhiệm vụ ra ngoài hàng rào an toàn để tránh thương vong do sập thứ cấp.")
                }),
            new FireDecisionStep(
                "QUYẾT ĐỊNH 2/3 · ỔN ĐỊNH NẠN NHÂN MẮC KẸT ĐÚNG KỸ THUẬT",
                "Nạn nhân vẫn tỉnh táo nhưng đau chân bị kẹt dưới dầm gỗ/sắt và nhiều bụi bê tông. Bạn hỗ trợ thế nào trong khi chờ 114?",
                new[]
                {
                    new FireDecisionOption(
                        "Đội mũ bảo hộ, dùng khối gỗ chèn cố định phần dầm chống sập thêm, che bụi, trấn an giữ tỉnh táo và kiểm tra hô hấp",
                        true, 0, 0, 0f,
                        "Tuyệt vời! Bạn đã chèn chống giữ ổn định thanh dầm an toàn và giúp nạn nhân bình tĩnh chờ lực lượng 114!"),
                    new FireDecisionOption(
                        "Cố giật thật mạnh chân nạn nhân ra khỏi khe dầm dù nạn nhân kêu đau dữ dội",
                        false, 12, 10, 5f,
                        "CỰC KỲ NGUY HIỂM! Giật mạnh gây gãy xương hở, xuất huyết nặng hoặc làm sụp mảng dầm phía trên (-12 An toàn, -10 Xử lý).",
                        "Không cố giật mạnh phần cơ thể bị kẹt; chỉ chèn giữ cố định vật đè và chờ thiết bị kích chuyên dụng 114."),
                    new FireDecisionOption(
                        "Bỏ mặc nạn nhân một mình không nói chuyện để nạn nhân tự tìm cách chui ra",
                        false, 6, 10, 6f,
                        "KHÔNG PHÙ HỢP! Nạn nhân hoảng loạn tự vùng vẫy có thể làm đổ thêm khối gạch đá phía trên (-6 An toàn, -10 Xử lý).",
                        "Luôn giữ liên lạc bằng lời nói giúp nạn nhân giữ bình tĩnh, nằm yên bảo toàn sức lực.")
                }),
            new FireDecisionStep(
                "QUYẾT ĐỊNH 3/3 · PHỐI HỢP CNCH 114 & VẬN CHUYỂN BẰNG CÁNG CỨNG",
                "Đội cứu nạn 114 và y tế 115 đã tới nâng dầm giải phóng nạn nhân. Bước bàn giao cuối cùng bạn làm gì?",
                new[]
                {
                    new FireDecisionOption(
                        "Đỡ nạn nhân đứng dậy tập đi bộ ngay lập tức để kiểm tra xem chân còn bước được không",
                        false, 10, 10, 4f,
                        "NGUY HIỂM! Người bị đè ép công trình có nguy cơ gãy xương kín hoặc chấn thương cột sống/chèn ép (-10 An toàn, -10 Xử lý).",
                        "Không cho nạn nhân bị vùi lấp/đè ép tự đi lại; phải cố định trên cáng cứng và theo dõi y tế."),
                    new FireDecisionOption(
                        "Dẫn lối cho đội CNCH 114, hỗ trợ cố định nạn nhân trên cáng cứng, báo rõ thời gian bị kẹt cho bác sĩ 115",
                        true, 0, 0, 0f,
                        "Xuất sắc! Nạn nhân đã được cố định an toàn trên cáng cứng và bàn giao chuẩn xác cho lực lượng 114/115!"),
                    new FireDecisionOption(
                        "Cho công nhân tiếp tục thi công ngay dưới mảng giàn giáo vừa sập để kịp tiến độ",
                        false, 12, 10, 4f,
                        "VI PHẠM AN TOÀN NGHIÊM TRỌNG! Công trường phải tạm dừng và kiểm định kết cấu trước khi hoạt động lại (-12 An toàn, -10 Xử lý).",
                        "Phong tỏa hoàn toàn khu vực sập công trình cho tới khi cơ quan chức năng kiểm định độ an toàn kết cấu.")
                })
        },
        new[]
        {
            "1. Ngắt ngay nguồn điện/máy phát công trường, khoanh vùng phòng sập thứ cấp và gọi CNCH 114 + Cấp cứu 115.",
            "2. Luôn đội mũ bảo hộ; tuyệt đối KHÔNG tự ý kéo rút dầm nặng hay giật mạnh nạn nhân khi chưa chèn chống.",
            "3. Giữ liên lạc trấn an giúp nạn nhân bình tĩnh, tránh tự vùng vẫy gây sập thêm và che chắn giảm hít bụi.",
            "4. Phối hợp đội 114/115 dùng cáng cứng cố định vận chuyển nạn nhân và báo rõ thời gian bị đè ép."
        });
}

public sealed class RescueMissionSession
{
    private readonly List<string> mistakeLessons = new List<string>();

    public RescueScenarioDefinition Definition { get; }
    public float TimeLimit => Definition.TimeLimit;
    public float TimeRemaining { get; private set; }
    public int SafetyScore { get; private set; } = 30;
    public int DecisionScore { get; private set; } = 30;
    public int VictimsTotal => Definition.VictimsTotal;
    public int WrongDecisions { get; private set; }
    public int CurrentStepIndex { get; private set; }
    public bool IsDecisionComplete => CurrentStepIndex >= Definition.Steps.Length;
    public bool IsFinished { get; private set; }
    public bool Succeeded { get; private set; }
    public bool IsTimedOut { get; private set; }
    public string LastFeedback { get; private set; } = string.Empty;
    public bool LastChoiceWasCorrect { get; private set; } = true;
    public IReadOnlyList<string> MistakeLessons => mistakeLessons;

    public int VictimsRescued
    {
        get
        {
            if (IsTimedOut) return 0;
            if (VictimsTotal <= 1) return WrongDecisions >= 4 ? 0 : 1;
            if (WrongDecisions <= 1) return VictimsTotal;
            return Mathf.Max(1, VictimsTotal - 1);
        }
    }

    public int TimeScore => Succeeded
        ? Mathf.Clamp(Mathf.CeilToInt((TimeRemaining / Mathf.Max(1f, TimeLimit)) * 40f), 8, 40)
        : 0;

    public int PreparationBonus { get; private set; }

    public int TotalScore => Succeeded
        ? Mathf.Clamp(SafetyScore + DecisionScore + TimeScore + PreparationBonus, 0, 100)
        : 0;

    public void ApplyPreparationBonus(int points = 5)
    {
        PreparationBonus = Mathf.Clamp(PreparationBonus + Mathf.Max(0, points), 0, 10);
    }

    public int OverallStars
    {
        get
        {
            if (!Succeeded) return 0;
            if (TotalScore >= 85 && VictimsRescued == VictimsTotal) return 3;
            if (TotalScore >= 60) return 2;
            return 1;
        }
    }

    public int SafetyStars => ScoreToFiveStars(SafetyScore, 30f);
    public int DecisionStars => ScoreToFiveStars(DecisionScore, 30f);
    public int TimeStars => ScoreToFiveStars(TimeScore, 40f);

    public FireDecisionStep CurrentStep =>
        CurrentStepIndex >= 0 && CurrentStepIndex < Definition.Steps.Length
            ? Definition.Steps[CurrentStepIndex]
            : null;

    public RescueMissionSession(RescueScenarioDefinition definition)
    {
        Definition = definition;
        TimeRemaining = definition.TimeLimit;
    }

    public bool TickTimer(float deltaTime)
    {
        if (IsFinished) return false;
        TimeRemaining = Mathf.Max(0f, TimeRemaining - deltaTime);
        if (TimeRemaining <= 0f)
        {
            FailTimedOut();
            return true;
        }
        return false;
    }

    public bool SubmitOption(int optionIndex)
    {
        FireDecisionStep step = CurrentStep;
        if (step == null || IsFinished || optionIndex < 0 || optionIndex >= step.Options.Length)
            return false;

        FireDecisionOption option = step.Options[optionIndex];
        LastFeedback = option.Feedback;
        LastChoiceWasCorrect = option.IsCorrect;

        if (!option.IsCorrect)
        {
            WrongDecisions++;
            SafetyScore = Mathf.Max(0, SafetyScore - option.SafetyPenalty);
            DecisionScore = Mathf.Max(0, DecisionScore - option.DecisionPenalty);
            if (option.TimePenalty > 0f)
            {
                TimeRemaining = Mathf.Max(0f, TimeRemaining - option.TimePenalty);
                if (TimeRemaining <= 0f) FailTimedOut();
            }

            if (!string.IsNullOrEmpty(option.MistakeLesson) && !mistakeLessons.Contains(option.MistakeLesson))
            {
                mistakeLessons.Add(option.MistakeLesson);
            }

            return false;
        }

        CurrentStepIndex++;
        return true;
    }

    public void ApplyHazardPenalty(int safetyLoss)
    {
        if (IsFinished) return;
        SafetyScore = Mathf.Max(0, SafetyScore - Mathf.Max(1, safetyLoss));
    }

    public void CompleteSuccess()
    {
        if (IsFinished) return;
        IsFinished = true;
        Succeeded = true;
        IsTimedOut = false;
    }

    public void FailTimedOut()
    {
        if (IsFinished) return;
        IsFinished = true;
        Succeeded = false;
        IsTimedOut = true;
        TimeRemaining = 0f;
        LastFeedback = "Hết thời gian xử lý tình huống! Hãy thao tác nhanh và chính xác hơn ở ca tiếp theo.";
        LastChoiceWasCorrect = false;
    }

    private static int ScoreToFiveStars(float value, float max)
    {
        if (value <= 0f || max <= 0f) return 0;
        return Mathf.Clamp(Mathf.RoundToInt((value / max) * 5f), 1, 5);
    }
}
