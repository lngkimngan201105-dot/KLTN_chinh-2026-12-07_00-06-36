using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal static class CityUiKit
{
    internal static readonly Color CardBg = new Color(0.06f, 0.09f, 0.16f, 0.94f);
    internal static readonly Color CardBgDeep = new Color(0.055f, 0.085f, 0.15f, 1f);
    internal static readonly Color SubCardBg = new Color(0.095f, 0.145f, 0.24f, 1f);
    internal static readonly Color DividerColor = new Color(1f, 1f, 1f, 0.08f);
    internal static readonly Color BorderBlue = new Color(0.35f, 0.56f, 0.82f, 0.65f);
    internal static readonly Color BorderGold = new Color(0.96f, 0.74f, 0.25f, 0.92f);
    internal static readonly Color BorderDanger = new Color(0.95f, 0.34f, 0.22f, 0.92f);
    internal static readonly Color AccentDanger = new Color(0.86f, 0.22f, 0.14f, 0.96f);
    internal static readonly Color AccentSuccess = new Color(0.09f, 0.64f, 0.38f, 1f);
    internal static readonly Color AccentSuccessBorder = new Color(0.28f, 0.88f, 0.58f, 0.95f);
    internal static readonly Color AccentBlue = new Color(0.16f, 0.45f, 0.78f, 0.95f);
    internal static readonly Color TextPrimary = new Color(0.96f, 0.98f, 1f, 1f);
    internal static readonly Color TextMuted = new Color(0.76f, 0.84f, 0.94f, 0.95f);
    internal static readonly Color TextGold = new Color(1f, 0.85f, 0.38f, 1f);

    private static Canvas sharedCanvas;
    private static Font cachedFont;
    private static Font cachedSemiboldFont;
    private static bool hasDedicatedSemibold;
    private static Sprite cardSprite;
    private static Sprite pillSprite;
    private static Sprite barSprite;
    private static Sprite circleSprite;
    private static Sprite ringSprite;

    internal static Canvas GetOrCreateCanvas()
    {
        if (sharedCanvas != null) return sharedCanvas;

        EnsureEventSystem();

        GameObject canvasObj = new GameObject("CityGameplayHUD");
        sharedCanvas = canvasObj.AddComponent<Canvas>();
        sharedCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        sharedCanvas.sortingOrder = 50;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();
        return sharedCanvas;
    }

    internal static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        GameObject esObj = new GameObject("CityUiEventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<StandaloneInputModule>();
    }

    internal static Font GetFont()
    {
        if (cachedFont != null) return cachedFont;

        try
        {
            cachedFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Tahoma", "Arial" }, 18);
        }
        catch
        {
            cachedFont = null;
        }

        if (cachedFont == null)
        {
            cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        if (cachedFont == null)
        {
            cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        return cachedFont;
    }

    internal static Font GetSemiboldFont()
    {
        if (cachedSemiboldFont != null) return cachedSemiboldFont;

        try
        {
            cachedSemiboldFont = Font.CreateDynamicFontFromOSFont("Segoe UI Semibold", 18);
            hasDedicatedSemibold = cachedSemiboldFont != null;
        }
        catch
        {
            cachedSemiboldFont = null;
            hasDedicatedSemibold = false;
        }

        if (cachedSemiboldFont == null)
        {
            cachedSemiboldFont = GetFont();
        }

        return cachedSemiboldFont;
    }

    // Medium crisp rounded corners (10px radius) for cards and panels
    internal static Sprite GetRoundedSprite()
    {
        if (cardSprite != null) return cardSprite;
        cardSprite = BuildRoundedRectSprite(48, 10);
        return cardSprite;
    }

    // True flat-top/bottom pill (10px radius on 32px texture) — never squishes into a pointy oval!
    internal static Sprite GetPillSprite()
    {
        if (pillSprite != null) return pillSprite;
        pillSprite = BuildRoundedRectSprite(32, 10);
        return pillSprite;
    }

    // Crisp micro-rounded bar sprite (3px radius on 16px texture) for progress bars and thin stripes!
    internal static Sprite GetBarSprite()
    {
        if (barSprite != null) return barSprite;
        barSprite = BuildRoundedRectSprite(16, 3);
        return barSprite;
    }

    internal static Sprite GetCircleSprite()
    {
        if (circleSprite != null) return circleSprite;
        circleSprite = BuildCircleSprite(64, false);
        return circleSprite;
    }

    internal static Sprite GetRingSprite()
    {
        if (ringSprite != null) return ringSprite;
        ringSprite = BuildCircleSprite(64, true);
        return ringSprite;
    }

    internal static Image CreateRoundedImage(
        string name,
        Transform parent,
        Color color,
        bool pill = false,
        bool raycastTarget = true)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = pill ? GetPillSprite() : GetRoundedSprite();
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = raycastTarget;
        return img;
    }

    internal static Image CreateBarImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = GetBarSprite();
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    internal static Image CreateBorderedCard(
        string name,
        Transform parent,
        Color fillColor,
        Color borderColor,
        float borderThickness = 1.5f,
        bool pill = false)
    {
        Image border = CreateRoundedImage(name, parent, borderColor, pill, true);
        Shadow shadow = border.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
        shadow.effectDistance = new Vector2(0f, -4f);

        Image inner = CreateRoundedImage("Fill", border.transform, fillColor, pill, false);
        RectTransform innerRt = inner.rectTransform;
        innerRt.anchorMin = Vector2.zero;
        innerRt.anchorMax = Vector2.one;
        innerRt.offsetMin = new Vector2(borderThickness, borderThickness);
        innerRt.offsetMax = new Vector2(-borderThickness, -borderThickness);

        return border;
    }

    internal static Image CreateDivider(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = DividerColor;
        img.raycastTarget = false;
        LayoutElement le = go.AddComponent<LayoutElement>();
        le.minHeight = 1f;
        le.preferredHeight = 1f;
        return img;
    }

    internal static Text CreateText(
        string name,
        Transform parent,
        string content,
        int fontSize,
        Color color,
        TextAnchor alignment = TextAnchor.MiddleLeft,
        FontStyle style = FontStyle.Normal)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        Text txt = go.GetComponent<Text>();
        // Use clean Segoe UI Semibold for medium/small bold UI labels so Vietnamese diacritics stay crisp & even
        if (style == FontStyle.Bold && fontSize < 28)
        {
            txt.font = GetSemiboldFont();
            txt.fontStyle = hasDedicatedSemibold ? FontStyle.Normal : FontStyle.Bold;
        }
        else
        {
            txt.font = GetFont();
            txt.fontStyle = style;
        }
        txt.text = content;
        txt.fontSize = fontSize;
        txt.color = color;
        txt.alignment = alignment;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.supportRichText = true;
        txt.raycastTarget = false;
        return txt;
    }

    internal static Button CreateRoundedButton(
        string name,
        Transform parent,
        string label,
        int fontSize,
        Color normalColor,
        Color textColor,
        UnityEngine.Events.UnityAction onClick,
        TextAnchor textAlign = TextAnchor.MiddleCenter,
        bool pill = false)
    {
        Image bg = CreateRoundedImage(name, parent, Color.white, pill, true);
        Button btn = bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;

        Color hover = Color.Lerp(normalColor, Color.white, 0.14f);
        Color pressed = Color.Lerp(normalColor, Color.black, 0.18f);
        ColorBlock cb = btn.colors;
        cb.normalColor = normalColor;
        cb.highlightedColor = hover;
        cb.pressedColor = pressed;
        cb.selectedColor = hover;
        cb.disabledColor = new Color(normalColor.r, normalColor.g, normalColor.b, 0.4f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;

        if (onClick != null) btn.onClick.AddListener(onClick);

        Text txt = CreateText("Label", bg.transform, label, fontSize, textColor, textAlign, FontStyle.Bold);
        RectTransform trt = txt.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        bool isCompactIcon = !string.IsNullOrEmpty(label) && label.Trim().Length <= 2;
        if (isCompactIcon)
        {
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        }
        else
        {
            trt.offsetMin = new Vector2(12f, 2f);
            trt.offsetMax = new Vector2(-12f, -2f);
        }

        return btn;
    }

    internal static bool IsPointerOverRect(RectTransform rt)
    {
        if (rt == null || !rt.gameObject.activeInHierarchy) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(rt, Input.mousePosition, null);
    }

    internal static Rect GetScreenRect(RectTransform rt)
    {
        if (rt == null || !rt.gameObject.activeInHierarchy) return Rect.zero;
        Vector3[] corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        float xMin = corners[0].x;
        float xMax = corners[2].x;
        float yMin = corners[0].y;
        float yMax = corners[2].y;
        return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
    }

    internal static void Stretch(RectTransform rt, float padX, float padY)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }

    // ==================== SHARED MISSION SUMMARY MODAL ====================

    internal sealed class MissionSummaryModal
    {
        internal RectTransform OverlayRt;
        internal Image CardBorder;
        internal Image TagPillBg;
        internal Text TagText;
        internal Text HeaderText;
        internal Text StarsText;
        internal Image ScorePillBorder;
        internal Text ScoreRankText;
        internal Text SafetyStars;
        internal Text SafetyPts;
        internal Image SafetyBar;
        internal Text DecisionStars;
        internal Text DecisionPts;
        internal Image DecisionBar;
        internal Text TimeStars;
        internal Text TimePts;
        internal Image TimeBar;
        internal Text VictimsText;
        internal Text KnowTitleText;
        internal GameObject MistakeRow;
        internal Text MistakeText;
        internal readonly List<Text> TipBodyTexts = new List<Text>();
        internal Text ContinueLabel;

        internal void SetActive(bool active)
        {
            if (OverlayRt != null) OverlayRt.gameObject.SetActive(active);
        }

        internal void Populate(
            bool succeeded,
            int completedNumber,
            string title,
            int overallStars,
            int totalScore,
            int safetyScore,
            int safetyStars,
            int decisionScore,
            int decisionStars,
            int timeScore,
            int timeStars,
            int victimsRescued,
            int victimsTotal,
            int wrongDecisions,
            string knowledgeTitle,
            string mistakeReminder,
            string[] knowledgeTips)
        {
            CardBorder.color = succeeded ? BorderGold : BorderDanger;
            TagPillBg.color = succeeded
                ? new Color(0.09f, 0.54f, 0.34f, 1f)
                : new Color(0.76f, 0.18f, 0.14f, 1f);
            TagText.text = succeeded
                ? $"✓  NHIỆM VỤ HOÀN THÀNH  ·  CA #{completedNumber}"
                : "✕  NHIỆM VỤ CHƯA ĐẠT";
            HeaderText.text = title;

            string starStr = succeeded ? FireMissionSession.FormatStars(overallStars, 3) : "☆☆☆";
            StarsText.text = string.Join("  ", starStr.ToCharArray());

            string rankLabel;
            string rankHex;
            if (!succeeded) { rankLabel = "HẾT GIỜ"; rankHex = "#F87171"; }
            else if (overallStars >= 3) { rankLabel = "XUẤT SẮC"; rankHex = "#4ADE80"; }
            else if (overallStars == 2) { rankLabel = "TỐT"; rankHex = "#FCD34D"; }
            else { rankLabel = "ĐẠT YÊU CẦU"; rankHex = "#93C5FD"; }

            ScorePillBorder.color = succeeded ? BorderGold : BorderDanger;
            ScoreRankText.text = $"<color=#FCD34D><b>{totalScore} / 100 ĐIỂM</b></color>   <color=#475569>|</color>   <color={rankHex}><b>{rankLabel}</b></color>";

            SafetyStars.text = FireMissionSession.FormatStars(safetyStars, 5);
            SafetyPts.text = $"{safetyScore}/30";
            SafetyBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(safetyScore / 30f), 1f);

            DecisionStars.text = FireMissionSession.FormatStars(decisionStars, 5);
            DecisionPts.text = $"{decisionScore}/30";
            DecisionBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(decisionScore / 30f), 1f);

            TimeStars.text = FireMissionSession.FormatStars(timeStars, 5);
            TimePts.text = $"{timeScore}/40";
            TimeBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(timeScore / 40f), 1f);

            bool allSafe = victimsRescued == victimsTotal;
            VictimsText.color = allSafe ? new Color(0.35f, 0.95f, 0.6f, 1f) : TextGold;
            VictimsText.text = $"{(allSafe ? "✓ " : "")}{victimsRescued}/{victimsTotal} người an toàn   <color=#94A3B8>·  Lỗi sai: {wrongDecisions}</color>";

            KnowTitleText.text = knowledgeTitle;

            bool hasMistake = !string.IsNullOrEmpty(mistakeReminder);
            MistakeRow.SetActive(hasMistake);
            if (hasMistake) MistakeText.text = "Lưu ý: " + mistakeReminder;

            for (int i = 0; i < TipBodyTexts.Count; i++)
            {
                bool hasTip = knowledgeTips != null && i < knowledgeTips.Length;
                TipBodyTexts[i].transform.parent.gameObject.SetActive(hasTip);
                if (!hasTip) continue;
                string raw = knowledgeTips[i];
                int dot = raw.IndexOf('.');
                string body = dot >= 0 && dot + 1 < raw.Length ? raw.Substring(dot + 1).Trim() : raw;
                TipBodyTexts[i].text = body;
            }

            ContinueLabel.text = succeeded ? "TIẾP TỤC TUẦN TRA  →" : "THỬ LẠI CA TIẾP THEO  →";

            LayoutRebuilder.ForceRebuildLayoutImmediate(CardBorder.rectTransform);
        }
    }

    internal static MissionSummaryModal BuildMissionSummaryModal(
        Transform parent,
        string namePrefix,
        UnityEngine.Events.UnityAction onContinue)
    {
        var m = new MissionSummaryModal();

        // Backdrop
        GameObject overlay = new GameObject(namePrefix + "_SummaryOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        overlay.transform.SetParent(parent, false);
        m.OverlayRt = overlay.GetComponent<RectTransform>();
        Stretch(m.OverlayRt, 0f, 0f);
        overlay.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.09f, 0.74f);

        // Main card
        m.CardBorder = CreateBorderedCard(namePrefix + "_Card", overlay.transform, CardBgDeep, BorderGold, 1.8f);
        RectTransform cardRt = m.CardBorder.rectTransform;
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.anchoredPosition = Vector2.zero;
        cardRt.sizeDelta = new Vector2(548f, 0f);

        VerticalLayoutGroup vlg = m.CardBorder.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(20, 20, 18, 18);
        vlg.spacing = 12f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        m.CardBorder.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Transform fill = m.CardBorder.transform.Find("Fill");
        if (fill != null) fill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        // 1. Symmetrical Hero Header
        Image heroBg = CreateRoundedImage("HeroHeader", m.CardBorder.transform, new Color(0.085f, 0.135f, 0.23f, 1f), false, false);
        VerticalLayoutGroup heroVlg = heroBg.gameObject.AddComponent<VerticalLayoutGroup>();
        heroVlg.padding = new RectOffset(16, 16, 12, 14);
        heroVlg.spacing = 7f;
        heroVlg.childAlignment = TextAnchor.UpperCenter;
        heroVlg.childControlWidth = true;
        heroVlg.childControlHeight = true;
        heroVlg.childForceExpandWidth = true;
        heroVlg.childForceExpandHeight = false;

        // Status tag badge (properly sized pill, zero text clipping!)
        GameObject tagWrap = new GameObject("TagWrap", typeof(RectTransform));
        tagWrap.transform.SetParent(heroBg.transform, false);
        tagWrap.AddComponent<LayoutElement>().minHeight = 22f;
        HorizontalLayoutGroup tagHlg = tagWrap.AddComponent<HorizontalLayoutGroup>();
        tagHlg.childAlignment = TextAnchor.MiddleCenter;
        tagHlg.childControlWidth = false;
        tagHlg.childControlHeight = false;

        m.TagPillBg = CreateRoundedImage("TagPill", tagWrap.transform, new Color(0.09f, 0.54f, 0.34f, 1f), pill: true, raycastTarget: false);
        m.TagPillBg.rectTransform.sizeDelta = new Vector2(228f, 22f);
        m.TagText = CreateText("TagTxt", m.TagPillBg.transform, "", 10, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        Stretch(m.TagText.rectTransform, 8f, 0f);

        m.HeaderText = CreateText("Header", heroBg.transform, "", 18, TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
        m.HeaderText.gameObject.AddComponent<LayoutElement>().minHeight = 24f;

        // Symmetrical centered golden stars
        m.StarsText = CreateText("Stars", heroBg.transform, "★  ★  ★", 30, TextGold, TextAnchor.MiddleCenter, FontStyle.Bold);
        m.StarsText.gameObject.AddComponent<LayoutElement>().minHeight = 34f;
        Shadow starShadow = m.StarsText.gameObject.AddComponent<Shadow>();
        starShadow.effectColor = new Color(1f, 0.65f, 0f, 0.38f);
        starShadow.effectDistance = new Vector2(0f, -2f);

        // Symmetrical single centered score + rank capsule
        GameObject scoreWrap = new GameObject("ScoreWrap", typeof(RectTransform));
        scoreWrap.transform.SetParent(heroBg.transform, false);
        scoreWrap.AddComponent<LayoutElement>().minHeight = 30f;
        HorizontalLayoutGroup scoreHlg = scoreWrap.AddComponent<HorizontalLayoutGroup>();
        scoreHlg.childAlignment = TextAnchor.MiddleCenter;
        scoreHlg.childControlWidth = false;
        scoreHlg.childControlHeight = false;

        m.ScorePillBorder = CreateBorderedCard("ScorePill", scoreWrap.transform, new Color(0.055f, 0.09f, 0.16f, 1f), BorderGold, 1.2f, pill: true);
        m.ScorePillBorder.rectTransform.sizeDelta = new Vector2(246f, 28f);
        m.ScoreRankText = CreateText("ScoreRank", m.ScorePillBorder.transform, "", 12, TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
        Stretch(m.ScoreRankText.rectTransform, 10f, 0f);

        // 2. Scorecard Panel with razor-sharp flat progress bars
        Image scoreBox = CreateBorderedCard("ScoreBox", m.CardBorder.transform, SubCardBg, new Color(0.24f, 0.36f, 0.56f, 0.6f), 1f);
        Transform sbFill = scoreBox.transform.Find("Fill");
        if (sbFill != null) sbFill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        VerticalLayoutGroup sbVlg = scoreBox.gameObject.AddComponent<VerticalLayoutGroup>();
        sbVlg.padding = new RectOffset(16, 16, 10, 10);
        sbVlg.spacing = 6f;
        sbVlg.childControlWidth = true;
        sbVlg.childControlHeight = true;

        CreateMetricRow(scoreBox.transform, "An toàn", new Color(0.2f, 0.82f, 0.48f, 1f), out m.SafetyStars, out m.SafetyPts, out m.SafetyBar);
        CreateDivider("Div1", scoreBox.transform);
        CreateMetricRow(scoreBox.transform, "Xử lý tình huống", new Color(0.26f, 0.68f, 1f, 1f), out m.DecisionStars, out m.DecisionPts, out m.DecisionBar);
        CreateDivider("Div2", scoreBox.transform);
        CreateMetricRow(scoreBox.transform, "Thời gian", TextGold, out m.TimeStars, out m.TimePts, out m.TimeBar);
        CreateDivider("Div3", scoreBox.transform);

        GameObject vRow = new GameObject("Row_Victims", typeof(RectTransform));
        vRow.transform.SetParent(scoreBox.transform, false);
        vRow.AddComponent<LayoutElement>().minHeight = 24f;
        HorizontalLayoutGroup vhlg = vRow.AddComponent<HorizontalLayoutGroup>();
        vhlg.spacing = 10f;
        vhlg.childAlignment = TextAnchor.MiddleLeft;
        vhlg.childControlWidth = true;
        vhlg.childControlHeight = true;
        vhlg.childForceExpandWidth = false;

        Text vLbl = CreateText("Lbl", vRow.transform, "Người được hỗ trợ", 13, TextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
        vLbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 136f;
        m.VictimsText = CreateText("Val", vRow.transform, "", 13, new Color(0.35f, 0.95f, 0.6f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
        m.VictimsText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        // 3. Life-Skills Knowledge Card with hanging-indent rows (ZERO awkward wrapping!)
        Image knowBox = CreateBorderedCard("KnowledgeBox", m.CardBorder.transform, new Color(0.055f, 0.145f, 0.145f, 1f), new Color(0.18f, 0.58f, 0.42f, 0.72f), 1.2f);
        Transform kbFill = knowBox.transform.Find("Fill");
        if (kbFill != null) kbFill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        // Flat vertical emerald accent bar (uses micro-rounded BarSprite — NEVER pinched into a needle!)
        Image stripe = CreateBarImage("AccentStripe", knowBox.transform, new Color(0.2f, 0.84f, 0.54f, 1f));
        stripe.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform asRt = stripe.rectTransform;
        asRt.anchorMin = new Vector2(0f, 0f);
        asRt.anchorMax = new Vector2(0f, 1f);
        asRt.pivot = new Vector2(0f, 0.5f);
        asRt.offsetMin = new Vector2(8f, 11f);
        asRt.offsetMax = new Vector2(12f, -11f);

        VerticalLayoutGroup kbVlg = knowBox.gameObject.AddComponent<VerticalLayoutGroup>();
        kbVlg.padding = new RectOffset(22, 16, 11, 12);
        kbVlg.spacing = 6f;
        kbVlg.childControlWidth = true;
        kbVlg.childControlHeight = true;
        kbVlg.childForceExpandWidth = true;
        kbVlg.childForceExpandHeight = false;

        m.KnowTitleText = CreateText("KnowTitle", knowBox.transform, "", 11, new Color(0.45f, 0.96f, 0.68f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
        m.KnowTitleText.gameObject.AddComponent<LayoutElement>().minHeight = 16f;

        // Optional mistake callout row
        GameObject mistRow = new GameObject("MistakeRow", typeof(RectTransform));
        mistRow.transform.SetParent(knowBox.transform, false);
        Image mistBg = CreateBarImage("Bg", mistRow.transform, new Color(0.42f, 0.24f, 0.08f, 0.55f));
        mistBg.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Stretch(mistBg.rectTransform, 0f, 0f);
        VerticalLayoutGroup mVlg = mistRow.AddComponent<VerticalLayoutGroup>();
        mVlg.padding = new RectOffset(8, 8, 5, 5);
        mVlg.childControlWidth = true;
        mVlg.childControlHeight = true;
        m.MistakeText = CreateText("MistTxt", mistRow.transform, "", 11, TextGold, TextAnchor.UpperLeft, FontStyle.Bold);
        m.MistakeRow = mistRow;
        mistRow.SetActive(false);

        // 4 clean hanging-indent knowledge rows
        for (int i = 0; i < 4; i++)
        {
            GameObject tipRow = new GameObject("Tip_" + (i + 1), typeof(RectTransform));
            tipRow.transform.SetParent(knowBox.transform, false);
            HorizontalLayoutGroup thlg = tipRow.AddComponent<HorizontalLayoutGroup>();
            thlg.spacing = 8f;
            thlg.childAlignment = TextAnchor.UpperLeft;
            thlg.childControlWidth = true;
            thlg.childControlHeight = true;
            thlg.childForceExpandWidth = false;
            thlg.childForceExpandHeight = false;

            Text num = CreateText("Num", tipRow.transform, $"0{i + 1}", 11, TextGold, TextAnchor.UpperCenter, FontStyle.Bold);
            LayoutElement numLe = num.gameObject.AddComponent<LayoutElement>();
            numLe.minWidth = 20f;
            numLe.preferredWidth = 20f;

            Text body = CreateText("Body", tipRow.transform, "", 12, new Color(0.91f, 0.96f, 0.96f, 1f), TextAnchor.UpperLeft);
            body.lineSpacing = 1.15f;
            body.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            m.TipBodyTexts.Add(body);
        }

        // 4. Polished centered CTA Button with crisp emerald border
        GameObject btnWrap = new GameObject("BtnWrap", typeof(RectTransform));
        btnWrap.transform.SetParent(m.CardBorder.transform, false);
        btnWrap.AddComponent<LayoutElement>().minHeight = 42f;
        HorizontalLayoutGroup bhlg = btnWrap.AddComponent<HorizontalLayoutGroup>();
        bhlg.childAlignment = TextAnchor.MiddleCenter;
        bhlg.childControlWidth = false;
        bhlg.childControlHeight = false;

        Image btnFrame = CreateRoundedImage("CtaFrame", btnWrap.transform, AccentSuccessBorder, pill: true, raycastTarget: false);
        btnFrame.rectTransform.sizeDelta = new Vector2(244f, 38f);
        Shadow btnShadow = btnFrame.gameObject.AddComponent<Shadow>();
        btnShadow.effectColor = new Color(0f, 0f, 0f, 0.36f);
        btnShadow.effectDistance = new Vector2(0f, -3f);

        Button contBtn = CreateRoundedButton(
            "ContinueBtn", btnFrame.transform, "TIẾP TỤC TUẦN TRA  →", 13,
            AccentSuccess, Color.white, onContinue, TextAnchor.MiddleCenter, pill: true);
        Stretch(contBtn.GetComponent<RectTransform>(), 1.5f, 1.5f);
        m.ContinueLabel = contBtn.GetComponentInChildren<Text>();

        m.OverlayRt.gameObject.SetActive(false);
        return m;
    }

    private static void CreateMetricRow(
        Transform parent, string label, Color barColor,
        out Text starText, out Text rightText, out Image barFill)
    {
        GameObject row = new GameObject("Row_" + label, typeof(RectTransform));
        row.transform.SetParent(parent, false);
        row.AddComponent<LayoutElement>().minHeight = 24f;

        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;

        Text lbl = CreateText("Label", row.transform, label, 13, TextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
        lbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 136f;

        starText = CreateText("Stars", row.transform, "★★★★★", 14, TextGold, TextAnchor.MiddleLeft, FontStyle.Bold);
        starText.gameObject.AddComponent<LayoutElement>().preferredWidth = 88f;

        // Crisp flat progress bar using BarSprite (radius = 3px -> ZERO oval squishing!)
        GameObject trackWrap = new GameObject("BarWrap", typeof(RectTransform));
        trackWrap.transform.SetParent(row.transform, false);
        LayoutElement trackLe = trackWrap.AddComponent<LayoutElement>();
        trackLe.flexibleWidth = 1f;
        trackLe.minHeight = 7f;

        Image track = CreateBarImage("Track", trackWrap.transform, new Color(0.05f, 0.08f, 0.14f, 1f));
        RectTransform trt = track.rectTransform;
        trt.anchorMin = new Vector2(0f, 0.5f);
        trt.anchorMax = new Vector2(1f, 0.5f);
        trt.pivot = new Vector2(0.5f, 0.5f);
        trt.sizeDelta = new Vector2(0f, 7f);

        barFill = CreateBarImage("Fill", track.transform, barColor);
        RectTransform frt = barFill.rectTransform;
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = Vector2.zero;
        frt.offsetMax = Vector2.zero;

        rightText = CreateText("Pts", row.transform, "30/30", 13, TextPrimary, TextAnchor.MiddleRight, FontStyle.Bold);
        rightText.gameObject.AddComponent<LayoutElement>().preferredWidth = 52f;
    }

    private static Sprite BuildRoundedRectSprite(int size, int radius)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float r = Mathf.Clamp(radius, 1f, size * 0.4f);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                float dx = Mathf.Max(0f, Mathf.Max(r - px, px - (size - r)));
                float dy = Mathf.Max(0f, Mathf.Max(r - py, py - (size - r)));
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(r - dist + 0.55f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        float border = Mathf.Min(radius + 1, size * 0.42f);
        return Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(border, border, border, border));
    }

    private static Sprite BuildCircleSprite(int size, bool hollow)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float half = size * 0.5f;
        float outerR = half - 1.5f;
        float innerR = hollow ? outerR * 0.72f : 0f;
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(outerR - dist + 0.75f);
                if (hollow) alpha *= Mathf.Clamp01(dist - innerR + 0.75f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
