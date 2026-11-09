using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BreadPrototype
{
    // Baking screens drawn from the Figma "연습 ·" panels. The art in Resources/BakeUI is exported at 2x
    // from the Figma page "Unity 내보내기"; every rect below is in Figma panel coordinates (798x681),
    // offset by the panel's position on the 1280x720 canvas.
    public sealed partial class BreadAdventure
    {
        private static readonly Vector2 BakeOrigin = new(21, 20);
        private static readonly Color BakeInk = C("#58351E"), BakeLine = C("#E4BC9C"), BakeGuide = C("#785A3D");
        private static readonly Color BakeDone = C("#8DB27A"), BakeStart = C("#F5B54F"), BakeEnd = C("#739A61");
        private static readonly string[] IngredientArt = { "flour", "water", "yeast", "butter", "cream", "salt", "sugar", "oil" };
        // Where each ingredient sits inside the 355px bowl art; water and flour are full-bowl layers.
        private static readonly Rect[] BowlLayers =
        {
            new(0,0,355,355), new(0,0,355,355), new(226,202,68,49), new(196,149,77,61),
            new(164,219,81,63), new(218,107,48,35), new(252,258,48,35), new(240,160,60,34)
        };
        private static readonly int[] BowlOrder = { 1, 0, 4, 3, 5, 6, 7, 2 };
        private static readonly Rect[] KneadDough =
        {
            new(297,319,205,173), new(297,319,205,173), new(297,319,205,173), new(294,306,214,200),
            new(297,319,205,173), new(294,307,210,198), new(294,306,214,200), new(297,319,205,173)
        };
        private static readonly Rect[] ShapeArt =
        {
            new(113,238,562,340), new(146,317,506,146), new(211,237,349,330), new(204,277,380,240),
            new(185,285,427,268), new(242,252,304,288), new(210,230,367,343), new(233,234,322,307)
        };
        private static readonly Rect StarArt = new(243,244,311,288);
        private static readonly Rect[] ResultArt =
        {
            new(211,228,376,289), new(194,225,398,289), new(219,233,359,268), new(210,252,368,230),
            new(194,231,410,287), new(234,228,332,289), new(234,233,332,274), new(233,234,332,265)
        };
        private static readonly string[] ShapeGestures =
        {
            "반죽을 잡고 틀을 따라 한 바퀴 돌아요.",
            "왼쪽에서 오른쪽으로 긴 물결을 따라 밀어요.",
            "바깥에서 안쪽으로 둥글게 말아요.",
            "초승달 한쪽 끝에서 반대쪽 끝까지 따라가요.",
            "지그재그로 반죽을 밀어 층을 잡아요.",
            "타원형 틀을 한 바퀴 돌며 크림을 둘러요.",
            "소용돌이 안쪽에서 바깥쪽으로 크림 반죽을 말아요.",
            "꽃잎 모양을 따라 반죽을 빚어요."
        };

        // Shaping guides sampled from the Figma drag paths (65 points each, panel coordinates).
        private static readonly float[] BaguettePath =
        {
            129,394.9f, 136.5f,399.8f, 144,404.8f, 151.5f,409.8f, 159,414.7f, 166.8f,419.2f, 175.1f,422.6f, 183.4f,426, 191.7f,429.4f, 200.2f,432.4f,
            209.1f,433.9f, 217.9f,435.4f, 226.8f,437, 235.7f,437.5f, 244.7f,437.2f, 253.7f,436.9f, 262.7f,436.6f, 271.5f,434.7f, 280.3f,432.9f, 289.1f,431,
            297.8f,428.7f, 306.3f,425.8f, 314.8f,422.9f, 323.3f,419.9f, 331.6f,416.5f, 339.9f,412.9f, 348.1f,409.3f, 356.4f,405.7f, 364.5f,401.8f, 372.6f,397.9f,
            380.7f,394, 388.8f,390.1f, 396.9f,386.2f, 405,382.4f, 413.2f,378.5f, 421.3f,374.7f, 429.6f,371.2f, 437.9f,367.6f, 446.1f,364.1f, 454.5f,360.9f,
            463.1f,358, 471.6f,355.1f, 480.1f,352.2f, 488.8f,350, 497.6f,348.1f, 506.4f,346.3f, 515.2f,344.4f, 524.1f,343.6f, 533.1f,343.1f, 542.1f,342.7f,
            551.1f,342.2f, 560,343.1f, 569,344.3f, 577.9f,345.4f, 586.8f,346.6f, 595.5f,348.9f, 604,351.7f, 612.5f,354.6f, 621.1f,357.4f, 629.5f,360.5f,
            637.4f,364.8f, 645.3f,369.1f, 653.2f,373.4f, 661.1f,377.7f, 669,382
        };
        private static readonly float[] CampagnePath =
        {
            204,455, 208.2f,438.9f, 212.4f,422.8f, 217,406.8f, 223.2f,391.4f, 229.4f,375.9f, 236.9f,361.2f, 245.2f,346.7f, 254.1f,332.8f, 264.4f,319.7f,
            275.2f,307.1f, 287.5f,295.9f, 300.3f,285.3f, 314.3f,276.3f, 328.9f,268.6f, 344.3f,262.2f, 360.3f,258, 376.6f,254.9f, 393.2f,254.6f, 409.8f,255.8f,
            426.1f,258.6f, 441.8f,264.2f, 456.9f,271, 471,279.8f, 483.8f,290.3f, 496,301.6f, 506,314.9f, 515.3f,328.6f, 522.7f,343.5f, 529.1f,358.8f,
            534,374.7f, 537.5f,390.8f, 539.1f,407.4f, 539.4f,424, 538,440.5f, 534.6f,456.7f, 529.9f,472.7f, 522.3f,487.5f, 513.1f,501.2f, 502.4f,513.9f,
            489.7f,524.6f, 475.6f,533.5f, 460.7f,540.6f, 445,546, 428.6f,548.8f, 412,549.5f, 395.5f,548.3f, 379.2f,545, 363.7f,538.9f, 349.4f,530.6f,
            336.4f,520.4f, 324.9f,508.4f, 316,494.4f, 309.2f,479.3f, 303.7f,463.6f, 301.7f,447.1f, 302.6f,430.6f, 307.5f,414.7f, 316.6f,401, 330.4f,392.1f,
            346.7f,391.1f, 361.8f,397.7f, 374,409, 383.6f,422.5f, 391.1f,437.3f
        };
        private static readonly float[] CrescentPath =
        {
            238,445, 241.1f,440, 244.1f,434.9f, 247.4f,430, 250.8f,425.2f, 254.4f,420.5f, 258.1f,416, 262,411.5f, 266,407.2f, 270.2f,403.1f,
            274.5f,399.1f, 278.9f,395.2f, 283.6f,391.6f, 288.3f,388, 293.2f,384.8f, 298.2f,381.6f, 303.3f,378.7f, 308.5f,375.9f, 313.8f,373.4f, 319.2f,371,
            324.7f,368.8f, 330.2f,366.9f, 335.8f,365.1f, 341.5f,363.5f, 347.2f,362.1f, 353,360.9f, 358.8f,359.8f, 364.6f,359, 370.5f,358.2f, 376.3f,357.7f,
            382.2f,357.3f, 388.1f,357.1f, 394,357, 399.9f,357.1f, 405.8f,357.3f, 411.7f,357.7f, 417.5f,358.2f, 423.4f,359, 429.2f,359.8f, 435,360.9f,
            440.8f,362.1f, 446.5f,363.5f, 452.2f,365.1f, 457.8f,366.9f, 463.3f,368.8f, 468.8f,371, 474.2f,373.4f, 479.5f,375.9f, 484.7f,378.7f, 489.8f,381.6f,
            494.8f,384.8f, 499.7f,388, 504.4f,391.6f, 509.1f,395.2f, 513.5f,399.1f, 517.8f,403.1f, 522,407.2f, 526,411.5f, 529.9f,416, 533.6f,420.5f,
            537.2f,425.2f, 540.6f,430, 543.9f,434.9f, 546.9f,440, 550,445
        };
        private static readonly float[] ZigzagPath =
        {
            161,264, 168.8f,271.4f, 176.5f,278.9f, 184.3f,286.3f, 192,293.7f, 199.8f,301.1f, 207.5f,308.6f, 215.3f,316, 223,323.4f, 230.8f,330.9f,
            238.5f,338.3f, 246.3f,345.7f, 254,353.2f, 261.8f,360.6f, 269.6f,368, 277.3f,375.4f, 285.1f,382.9f, 292.7f,385.6f, 300.1f,377.8f, 307.5f,370,
            314.9f,362.2f, 322.3f,354.4f, 329.7f,346.6f, 337.1f,338.8f, 344.4f,331, 351.8f,323.3f, 359.2f,315.5f, 366.6f,307.7f, 374,299.9f, 381.4f,292.1f,
            388.8f,284.3f, 396.2f,276.5f, 403.6f,268.7f, 410.8f,267.2f, 417.7f,275.4f, 424.6f,283.7f, 431.5f,291.9f, 438.4f,300.1f, 445.4f,308.3f, 452.3f,316.5f,
            459.2f,324.7f, 466.1f,333, 473,341.2f, 480,349.4f, 486.9f,357.6f, 493.8f,365.8f, 500.7f,374, 507.6f,382.2f, 514.7f,385.7f, 522.3f,378.1f,
            529.9f,370.5f, 537.5f,362.9f, 545.1f,355.3f, 552.6f,347.7f, 560.2f,340.1f, 567.8f,332.5f, 575.4f,324.9f, 582.9f,317.3f, 590.5f,309.6f, 598.1f,302,
            605.7f,294.4f, 613.3f,286.8f, 620.8f,279.2f, 628.4f,271.6f, 636,264
        };
        private static readonly float[] CakePath =
        {
            287.2f,382.5f, 289.7f,373.2f, 292.2f,363.8f, 296.2f,355.1f, 300.3f,346.3f, 306,338.5f, 311.9f,330.9f, 318.9f,324.2f, 326.3f,318.1f, 334.4f,312.8f,
            342.9f,308.4f, 351.8f,304.5f, 361.1f,301.9f, 370.5f,299.7f, 380.1f,298.6f, 389.7f,298.2f, 399.4f,298.6f, 408.9f,300, 418.4f,301.8f, 427.5f,304.9f,
            436.6f,308.3f, 445.1f,312.8f, 453.3f,317.9f, 460.9f,323.8f, 467.9f,330.4f, 474.5f,337.5f, 480,345.4f, 485.2f,353.5f, 489.1f,362.4f, 492.8f,371.3f,
            494.6f,380.8f, 496.3f,390.3f, 497.6f,399.8f, 497.4f,409.5f, 497.1f,419.1f, 495.2f,428.6f, 492.8f,437.9f, 489,446.7f, 484.4f,455.2f, 478.6f,462.9f,
            472.1f,470, 464.5f,475.9f, 456.6f,481.4f, 447.8f,485.4f, 438.9f,489.1f, 429.5f,491.2f, 420,493.2f, 410.4f,493.6f, 400.7f,493.9f, 391.1f,492.7f,
            381.6f,491.4f, 372.3f,488.7f, 363.1f,485.8f, 354.3f,481.8f, 345.7f,477.4f, 337.6f,472.2f, 329.9f,466.4f, 322.6f,460.1f, 316.1f,453, 309.6f,445.8f,
            304.6f,437.6f, 299.5f,429.3f, 295.4f,420.6f, 291.9f,411.6f, 288.5f,402.6f
        };
        private static readonly float[] SpiralPath =
        {
            421.5f,404.3f, 413.3f,421.8f, 396.6f,431.2f, 377.5f,431.6f, 359.8f,423.9f, 347.6f,409.1f, 342.4f,390.5f, 346.6f,371.7f, 357.3f,355.7f, 373.5f,345.1f,
            391.9f,339.3f, 411.2f,339.8f, 429.7f,345.4f, 446.1f,355.6f, 458.2f,370.8f, 465.9f,388.5f, 467.4f,407.7f, 462.8f,426.5f, 453.8f,443.6f, 440,457.1f,
            423.3f,467, 405.1f,473.5f, 385.9f,475.3f, 366.6f,472.9f, 348.1f,467.2f, 331.2f,457.8f, 317.2f,444.4f, 306.2f,428.4f, 298.5f,410.7f, 296.2f,391.5f,
            298.4f,372.3f, 304.2f,353.8f, 313.9f,337, 327.4f,323.2f, 343.2f,311.9f, 360.5f,303.2f, 379.1f,297.7f, 398.4f,296.2f, 417.7f,297.7f, 436.7f,301.7f,
            454.8f,308.6f, 471,319.1f, 485.2f,332.3f, 497.3f,347.5f, 506.8f,364.3f, 512.4f,382.9f, 513.8f,402.2f, 512.1f,421.5f, 507.4f,440.3f, 499.2f,457.8f,
            487.5f,473.2f, 473.5f,486.7f, 457.9f,498.1f, 440.8f,507.4f, 422.5f,513.7f, 403.4f,516.9f, 384,517.6f, 364.7f,516.2f, 345.7f,512.6f, 327.5f,506,
            311.3f,495.3f, 297.1f,482.1f, 284.1f,467.7f, 271.7f,452.8f, 259.1f,438.1f
        };
        private static readonly float[] StarPath =
        {
            278.2f,352.3f, 292.4f,351, 306.5f,349.7f, 320.7f,348.4f, 334.9f,347.1f, 349.1f,345.8f, 361.2f,340.2f, 366.9f,327.2f, 372.6f,314.1f, 378.3f,301.1f,
            384,288, 389.7f,275, 395.6f,262, 404,268.6f, 409.7f,281.6f, 415.4f,294.7f, 421.1f,307.7f, 426.8f,320.8f, 432.5f,333.8f, 440.5f,344.9f,
            454.6f,346.5f, 468.8f,347.8f, 483,349.1f, 497.2f,350.4f, 511.3f,351.7f, 525.5f,353, 526.5f,361.7f, 515.7f,371, 505,380.4f, 494.3f,389.7f,
            483.5f,399, 472.8f,408.4f, 462.9f,418.4f, 464.6f,432.4f, 467.7f,446.2f, 470.9f,460.1f, 474.1f,474, 477.2f,487.9f, 480.4f,501.7f, 474.6f,508.5f,
            462.3f,501.3f, 450.1f,494.1f, 437.8f,486.9f, 425.5f,479.7f, 413.2f,472.5f, 400.8f,465.5f, 387.8f,469.8f, 375.5f,477, 363.3f,484.2f, 351,491.4f,
            338.7f,498.6f, 326.4f,505.8f, 315.3f,506.9f, 318.1f,493, 321.3f,479.1f, 324.4f,465.2f, 327.6f,451.4f, 330.8f,437.5f, 333.9f,423.6f, 327.7f,411.8f,
            317,402.5f, 306.2f,393.1f, 295.5f,383.8f, 284.7f,374.5f, 274,365.1f
        };

        private readonly Dictionary<string, Texture2D> bakeArt = new();
        private Texture2D bakeDot;
        private Vector2[][] shapePaths;
        // Never serialized: GUIStyles restored by a script reload ignore font, size and alignment.
        [System.NonSerialized] private GUIStyle bakeTitle, bakeHeading, bakeSection, bakeSmall, bakeCounter, bakeHint, bakeRight, bakeTab, bakeTabActive, bakeButton, bakeStart, bakeCard, bakeNote,
            foldTitle, foldHint, foldLayer, foldTab, nameTitle, nameTitleShop, nameSubtitle, nameLabel, nameText, nameCount, nameButton,
            menuTitle, menuButton, menuDescription, questRoom, questStory, questName, questGoal, stampTitle, stampHint;
        private float kneadPulse = -10;

        private void SetupBakeStyles()
        {
            // Gaegu (OFL) is the Figma font; sizes and weights follow the Figma text layers.
            Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold"), regular = Resources.Load<Font>("Fonts/Gaegu-Regular");
            if (bold == null) bold = koreanFont;
            if (regular == null) regular = bold;
            bakeTitle = BakeStyle(bold, 35, TextAnchor.MiddleLeft);
            bakeSection = BakeStyle(bold, 32, TextAnchor.MiddleLeft);
            bakeHeading = BakeStyle(bold, 32, TextAnchor.UpperLeft);
            bakeSmall = BakeStyle(regular, 18, TextAnchor.UpperLeft);
            bakeCounter = BakeStyle(regular, 25, TextAnchor.MiddleCenter);
            bakeHint = BakeStyle(bold, 25, TextAnchor.UpperCenter);
            bakeRight = BakeStyle(regular, 20, TextAnchor.UpperRight);
            bakeTab = BakeStyle(regular, 25, TextAnchor.MiddleCenter);
            bakeTabActive = BakeStyle(bold, 30, TextAnchor.MiddleCenter);
            bakeButton = BakeStyle(bold, 27, TextAnchor.MiddleCenter);
            bakeStart = BakeStyle(bold, 40, TextAnchor.MiddleCenter);
            bakeCard = BakeStyle(regular, 20, TextAnchor.UpperCenter);
            bakeNote = BakeStyle(regular, 18, TextAnchor.MiddleCenter);
            foldTitle = BakeStyle(bold, 37, TextAnchor.UpperLeft);
            foldHint = BakeStyle(bold, 20, TextAnchor.UpperLeft);
            foldLayer = BakeStyle(bold, 23, TextAnchor.UpperLeft);
            foldTab = BakeStyle(bold, 23, TextAnchor.MiddleCenter);
            nameTitle = BakeStyle(bold, 45, TextAnchor.UpperCenter);
            nameTitleShop = BakeStyle(bold, 42, TextAnchor.UpperCenter);
            nameSubtitle = BakeStyle(bold, 25, TextAnchor.UpperCenter);
            nameLabel = BakeStyle(bold, 26, TextAnchor.UpperLeft);
            nameText = BakeStyle(bold, 28, TextAnchor.MiddleLeft);
            nameCount = BakeStyle(bold, 26, TextAnchor.MiddleRight);
            nameButton = BakeStyle(bold, 23, TextAnchor.MiddleCenter);
            menuTitle = BakeStyle(bold, 36, TextAnchor.UpperCenter);
            menuButton = BakeStyle(bold, 25, TextAnchor.MiddleCenter);
            menuDescription = BakeStyle(bold, 23, TextAnchor.UpperCenter);
            questRoom = BakeStyle(regular, 18, TextAnchor.UpperLeft);
            questStory = BakeStyle(regular, 18, TextAnchor.UpperRight);
            questName = BakeStyle(bold, 30, TextAnchor.UpperLeft);
            questGoal = BakeStyle(regular, 13, TextAnchor.UpperLeft);
            stampTitle = BakeStyle(bold, 38, TextAnchor.UpperCenter);
            stampHint = BakeStyle(bold, 25, TextAnchor.UpperCenter);
        }

        private static GUIStyle BakeStyle(Font font, int size, TextAnchor align)
        {
            var style = new GUIStyle(GUI.skin.label) { font = font, fontSize = size, alignment = align, wordWrap = true, clipping = TextClipping.Overflow };
            style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = BakeInk;
            return style;
        }

        private static Rect P(float x, float y, float w, float h) => new(BakeOrigin.x + x, BakeOrigin.y + y, w, h);
        private static Rect P(Rect r) => P(r.x, r.y, r.width, r.height);
        private static Vector2 P(float x, float y) => new(BakeOrigin.x + x, BakeOrigin.y + y);

        private void BakeLabel(float x, float y, float w, float h, string text, GUIStyle style) => GUI.Label(P(x, y, w, h), text, style);

        private void Art(string name, Rect rect)
        {
            if (!bakeArt.TryGetValue(name, out Texture2D texture))
                bakeArt[name] = texture = Resources.Load<Texture2D>("BakeUI/" + name);
            if (texture != null) GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill);
        }

        // Nine-slice draw so rounded art keeps its corners at any size; border is in Figma px (art is 2x).
        private void SlicedArt(string name, Rect rect, float border)
        {
            if (!bakeArt.TryGetValue(name, out Texture2D texture))
                bakeArt[name] = texture = Resources.Load<Texture2D>("BakeUI/" + name);
            if (texture == null) return;
            float b = Mathf.Min(border, rect.width / 2, rect.height / 2);
            float u = b * 2 / texture.width, v = b * 2 / texture.height;
            float[] xs = { rect.x, rect.x + b, rect.xMax - b, rect.xMax }, ys = { rect.y, rect.y + b, rect.yMax - b, rect.yMax };
            float[] us = { 0, u, 1 - u, 1 }, vs = { 1, 1 - v, v, 0 };
            // Inner pieces overlap their neighbours by a pixel so no seam shows after scaling.
            for (int row = 0; row < 3; row++)
            for (int column = 0; column < 3; column++)
                GUI.DrawTextureWithTexCoords(new Rect(xs[column], ys[row], xs[column + 1] - xs[column] + (column < 2 ? 1 : 0), ys[row + 1] - ys[row] + (row < 2 ? 1 : 0)), texture,
                    new Rect(us[column], vs[row + 1], us[column + 1] - us[column], vs[row] - vs[row + 1]));
        }

        private void Circle(Vector2 center, float radius, Color color)
        {
            if (bakeDot == null)
            {
                const int size = 64;
                bakeDot = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float edge = size / 2f - Vector2.Distance(new Vector2(x + .5f, y + .5f), Vector2.one * size / 2f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(edge) * 255));
                }
                bakeDot.SetPixels32(pixels);
                bakeDot.Apply();
            }
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2, radius * 2), bakeDot);
            GUI.color = previous;
        }

        private bool BakeButton(Rect rect, string caption, GUIStyle style = null)
        {
            bool hovered = GUI.enabled && rect.Contains(pointer);
            Color previous = GUI.color;
            GUI.color = !GUI.enabled ? new Color(1, 1, 1, .45f) : hovered ? new Color(1, .96f, .9f) : Color.white;
            SlicedArt("btn", rect, 16);
            GUI.color = previous;
            GUI.Label(new Rect(rect.x, rect.y + 2, rect.width, rect.height - 2), caption, style ?? bakeButton);
            return Clicked(rect, hovered);
        }

        private bool TimingButton(Rect rect, string caption)
        {
            if (timingPressed)
            {
                timingPressed = false;
                return true;
            }
            return BakeButton(rect, caption);
        }

        private void DrawBake()
        {
            if (bakeTitle == null) SetupBakeStyles();
            Recipe recipe = Recipes[bakeRecipe];
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(.16f, .1f, .08f, .25f));
            Art("panel_bg", P(0, 0, 798, 681));
            BakeLabel(29, 25, 600, 44, Josa(recipe.Name, "을", "를") + " 만들자 !", bakeTitle);
            for (int i = 0; i < StepNames.Length; i++)
            {
                Rect tab = P(27 + i * 124, 82, 119, 39);
                Art(i == (int)step ? "tab_active" : i < (int)step ? "tab_done" : "tab_todo", tab);
                GUI.Label(P(27 + i * 124, 82, 119, 41), StepNames[i], i == (int)step ? bakeTabActive : bakeTab);
            }
            Fill(P(29, 137, 740, 2), BakeLine);
            Rect close = P(737, 19, 38, 38);
            Art("btn_close", close);
            if (Clicked(close, close.Contains(pointer)))
            {
                CloseOverlay();
                return;
            }
            switch (step)
            {
                case Step.Ingredients: DrawIngredients(recipe); break;
                case Step.Knead: DrawKnead(); break;
                case Step.Shape: DrawShape(recipe); break;
                case Step.Technique: DrawTechniqueGame(); break;
                case Step.Oven: DrawOven(); break;
                case Step.Result: DrawResult(); break;
            }
        }

        private void StageHeader(string heading, string counter)
        {
            BakeLabel(46, 149, 520, 40, heading, bakeHeading);
            BakeLabel(585, 156, 164, 25, $"남은 기회 {2 - stageMisses}", bakeRight);
            if (!string.IsNullOrEmpty(counter)) BakeLabel(226, 189, 346, 28, counter, bakeCounter);
        }

        // Screens with a bottom button keep the hint above it; drag-only screens put it where the button would be.
        private void StageHint(string hint, bool aboveButton = true) => GUI.Label(aboveButton ? P(54, 544, 689, 56) : P(33, 602, 736, 56), string.IsNullOrEmpty(feedback) ? hint : feedback, bakeHint);

        private void DrawIngredients(Recipe recipe)
        {
            bool choosesTechniques = recipe.Techniques != 0;
            BakeLabel(34, 151, 310, 40, "재료 고르기", bakeSection);
            BakeLabel(385, 151, 369, 40, "담은 재료", bakeSection);
            Fill(P(360, 154, 2, 500), BakeLine);
            // The Figma layout has no hint or technique picker; creative recipes need both, so they squeeze the bowl.
            if (choosesTechniques) BakeLabel(385, 190, 385, 50, recipe.Hint, bakeSmall);
            for (int i = 0; i < Ingredients.Length; i++)
            {
                Vector2 corner = new(34 + i % 2 * 164, 202 + i / 2 * 109);
                Rect card = P(corner.x, corner.y, 153, 101);
                bool selected = (ingredientMask & (1 << i)) != 0;
                bool hot = card.Contains(pointer) || dragIngredient == i;
                Art(selected ? "card_selected" : hot ? "card_hover" : "card_normal", P(corner.x - 2, corner.y - 2, 157, 105));
                Art("icon_" + IngredientArt[i], P(corner.x + 32, corner.y + 7, 90, 63));
                BakeLabel(corner.x, corner.y + 71, 153, 25, Ingredients[i], bakeCard);
                if (pointerDown && card.Contains(pointer))
                {
                    if (selected) ingredientMask &= ~(1 << i);
                    else dragIngredient = i;
                    pointerDown = false;
                }
            }

            Rect bowl = choosesTechniques ? P(479, 240, 196, 196) : P(394, 191, 355, 355);
            DrawBowl(bowl, ingredientMask);
            if (dragIngredient >= 0 && bowl.Contains(pointer)) Circle(bowl.center, bowl.width * .47f, new Color(.73f, .85f, .62f, .35f));
            if (dragIngredient >= 0 && pointerUp)
            {
                if (bowl.Contains(pointer)) ingredientMask |= 1 << dragIngredient;
                dragIngredient = -1;
                pointerUp = false;
            }

            if (choosesTechniques) DrawTechniqueChoices();
            BakeLabel(382, 640, 387, 26, feedback, bakeNote);
            GUI.enabled = ingredientMask != 0;
            bool start = BakeButton(P(382, 572, 387, 66), "반죽 시작", bakeStart);
            GUI.enabled = true;
            if (start)
            {
                feedback = "";
                SetStep(Step.Knead);
            }
            if (dragIngredient >= 0)
                Art("icon_" + IngredientArt[dragIngredient], new Rect(pointer.x - 45, pointer.y - 32, 90, 63));
        }

        private void DrawBowl(Rect bowl, int mask)
        {
            float scale = bowl.width / 355;
            Art("bowl_base", bowl);
            foreach (int i in BowlOrder)
            {
                if ((mask & (1 << i)) == 0) continue;
                Rect layer = BowlLayers[i];
                Art("bowl_" + IngredientArt[i], new Rect(bowl.x + layer.x * scale, bowl.y + layer.y * scale, layer.width * scale, layer.height * scale));
            }
        }

        private bool BakeChip(Rect rect, string caption, bool on, bool enabled)
        {
            bool hovered = enabled && rect.Contains(pointer);
            Color previous = GUI.color;
            GUI.color = !enabled ? new Color(1, 1, 1, .45f) : hovered ? new Color(1, .96f, .9f) : Color.white;
            SlicedArt(on ? "tab_done" : "tab_todo", rect, 11);
            GUI.color = previous;
            GUI.Label(rect, caption, bakeNote);
            return enabled && Clicked(rect, hovered);
        }

        private void DrawTechniqueChoices()
        {
            if (bakeRecipe == 7)
            {
                BakeLabel(385, 440, 385, 24, "제조법을 눌러 역할에 맞는 기술을 지정하세요.", bakeSmall);
                for (int i = 0; i < Roles.Length; i++)
                {
                    int row = (i + 2) % Roles.Length;
                    float y = 466 + i * 24;
                    BakeLabel(385, y, 120, 22, Roles[row], bakeSmall);
                    string choice = roleChoices[row] < 0 ? "기술 고르기" : Techniques[roleChoices[row]];
                    if (BakeChip(P(505, y, 265, 22), choice, roleChoices[row] >= 0, true))
                        roleChoices[row] = roleChoices[row] == 3 ? -1 : roleChoices[row] + 1;
                }
                techniqueMask = 0;
                for (int i = 0; i < roleChoices.Length; i++)
                    if (roleChoices[i] == i) techniqueMask |= 1 << i;
                return;
            }
            BakeLabel(385, 442, 385, 24, "도감 기술 · 힌트에 맞는 기술을 골라요", bakeSmall);
            for (int i = 0; i < Techniques.Length; i++)
            {
                int bit = 1 << i;
                if (BakeChip(P(412 + i % 2 * 170, 474 + i / 2 * 38, 160, 30), Techniques[i], (techniqueMask & bit) != 0, true))
                    techniqueMask ^= bit;
            }
        }

        private void DrawKnead()
        {
            int required = Recipes[bakeRecipe].KneadChecks;
            float speed = .84f + bakeRecipe * .022f + kneads * .10f;
            float phase = Mathf.PingPong((Now - stageTime) * speed, 1);
            float target = .23f + (kneads * 5 + bakeRecipe) % 7 * .085f;
            float tolerance = .109f - bakeRecipe * .0015f - kneads * .0062f;
            StageHeader("반죽하기", $"성공 {kneads} / {required}");
            Art("knead_track", P(77, 227, 644, 21));
            Art("knead_zone", P(77 + 644 * (target - tolerance), 224, 644 * 2 * tolerance, 28));
            Art("knead_needle", P(77 + 644 * phase - 4, 219, 8, 40));
            Art("knead_bowl", P(267, 274, 263, 263));
            // The dough squashes briefly after each good knead.
            float squash = Mathf.Exp(-(Now - kneadPulse) * 7);
            Rect dough = P(KneadDough[bakeRecipe]);
            float width = dough.width * (1 + .08f * squash), height = dough.height * (1 - .07f * squash);
            Art("knead_dough_" + bakeRecipe, new Rect(dough.center.x - width / 2, dough.yMax - height, width, height));
            StageHint("바늘이 초록 구간에 들어오면 Space를 눌러요.");
            if (!TimingButton(P(31, 602, 738, 50), "반죽하기 [Space]")) return;
            if (Mathf.Abs(phase - target) > tolerance) { FailBakeStage("반죽 타이밍을 놓쳤어요."); return; }
            feedback = "좋아요!";
            kneadPulse = Now;
            if (++kneads == required) SetStep(Step.Shape);
            else stageTime = Now;
        }

        private void DrawShape(Recipe recipe)
        {
            bool garnish = bakeRecipe == 7 && shapes == 1;
            const int segments = 64;
            Vector2[] path = ShapePath(garnish);
            float tolerance = ShapeTolerance(shapeCheckpoint / (float)segments);
            Vector2 start = path[0], end = path[segments];
            StageHeader(garnish ? "별 장식 빚기" : recipe.Shape,
                shapeStart.HasValue ? $"성형 {Mathf.RoundToInt(shapeCheckpoint * 100f / segments)}%" : "");
            Art(garnish ? "shape_7b" : "shape_" + bakeRecipe, P(garnish ? StarArt : ShapeArt[bakeRecipe]));
            Vector2 mouse = pointer;
            if (pointerDown && Vector2.Distance(mouse, start) <= 26)
            {
                shapeStart = mouse;
                shapeCheckpoint = 0;
                shapeOutsideSince = -1;
                feedback = "";
                pointerDown = false;
            }
            if (shapeStart.HasValue)
            {
                float closest = float.PositiveInfinity;
                int reached = shapeCheckpoint;
                for (int i = Mathf.Max(0, shapeCheckpoint - 2); i < Mathf.Min(segments, shapeCheckpoint + 5); i++)
                {
                    Vector2 from = path[i], edge = path[i + 1] - from;
                    float fraction = Mathf.Clamp01(Vector2.Dot(mouse - from, edge) / edge.sqrMagnitude);
                    float distance = Vector2.Distance(mouse, from + edge * fraction);
                    if (distance >= closest) continue;
                    closest = distance;
                    reached = i + (fraction >= .76f ? 1 : 0);
                }
                if (closest <= tolerance || (shapeCheckpoint == segments && Vector2.Distance(mouse, end) <= tolerance))
                {
                    shapeCheckpoint = Mathf.Max(shapeCheckpoint, reached);
                    shapeOutsideSince = -1;
                }
                else if (shapeOutsideSince < 0) shapeOutsideSince = Now;
                else if (Now - shapeOutsideSince > .18f)
                {
                    FailBakeStage("선을 벗어났어요.");
                    return;
                }
            }
            for (int i = 0; i < shapeCheckpoint; i++) DrawShapeLine(path[i], path[i + 1], 7, BakeDone);
            Dashed(path, shapeCheckpoint, 6, 7, 3.2f, BakeGuide);
            Circle(end, 8, BakeEnd);
            float progress = shapeCheckpoint / (float)segments;
            if (shapeStart.HasValue)
                DragHandle(ShapePoint(progress, garnish), shapeOutsideSince >= 0 ? C("#E26F7C") : BakeStart);
            else Circle(start, 8 + Mathf.PingPong(Now * 6, 2), BakeStart);
            StageHint(garnish ? "별의 윤곽을 따라 꼭짓점을 하나씩 지나가요." : ShapeGestures[bakeRecipe], false);
            if (pointerUp && shapeStart.HasValue)
            {
                shapeStart = null;
                pointerUp = false;
                bool complete = shapeCheckpoint == segments && Vector2.Distance(mouse, end) <= tolerance;
                shapeCheckpoint = 0;
                if (!complete) { FailBakeStage("끝점에 닿기 전에 반죽을 놓았어요."); return; }
                shapes++;
                if (bakeRecipe == 7 && shapes == 1) { feedback = "꽃 반죽 완성. 별 장식을 따로 만들어요."; return; }
                FinishShaping();
            }
        }

        private float ShapeTolerance(float progress) => Mathf.Lerp(27, 15, progress) - bakeRecipe * .35f;

        private Vector2 ShapePoint(float progress, bool garnish)
        {
            Vector2[] path = ShapePath(garnish);
            float position = Mathf.Clamp01(progress) * (path.Length - 1);
            int index = Mathf.Min((int)position, path.Length - 2);
            return Vector2.Lerp(path[index], path[index + 1], position - index);
        }

        private Vector2[] ShapePath(bool garnish)
        {
            shapePaths ??= new[]
            {
                Resample(LoafOutline()), Points(BaguettePath), Points(CampagnePath), Points(CrescentPath),
                Points(ZigzagPath), Points(CakePath), Points(SpiralPath), Resample(PetalOutline()), Points(StarPath)
            };
            return shapePaths[garnish ? 8 : bakeRecipe];
        }

        private static Vector2[] Points(float[] xy)
        {
            var points = new Vector2[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = P(xy[i * 2], xy[i * 2 + 1]);
            return points;
        }

        // Evenly spaced points along a panel-space polyline, moved onto the canvas.
        private static Vector2[] Resample(List<Vector2> line, int count = 65)
        {
            var lengths = new float[line.Count];
            for (int i = 1; i < line.Count; i++) lengths[i] = lengths[i - 1] + Vector2.Distance(line[i - 1], line[i]);
            var points = new Vector2[count];
            int segment = 0;
            for (int i = 0; i < count; i++)
            {
                float distance = lengths[^1] * i / (count - 1);
                while (segment < line.Count - 2 && lengths[segment + 1] < distance) segment++;
                float fraction = Mathf.InverseLerp(lengths[segment], lengths[segment + 1], distance);
                points[i] = Vector2.Lerp(line[segment], line[segment + 1], fraction) + BakeOrigin;
            }
            return points;
        }

        // Clockwise around the loaf tin's rim, starting top-left and stopping just short of the start.
        private static List<Vector2> LoafOutline()
        {
            const float left = 187, right = 601, top = 302, bottom = 473, radius = 16;
            var line = new List<Vector2> { new(217, top) };
            void Corner(float cx, float cy, float from)
            {
                for (int step = 0; step <= 9; step++)
                {
                    float angle = (from + step * 10) * Mathf.Deg2Rad;
                    line.Add(new Vector2(cx + Mathf.Cos(angle) * radius, cy + Mathf.Sin(angle) * radius));
                }
            }
            Corner(right - radius, top + radius, -90);
            Corner(right - radius, bottom - radius, 0);
            Corner(left + radius, bottom - radius, 90);
            line.Add(new Vector2(left, top + radius));
            return line;
        }

        // Five rounded petals with one pointing up, starting on the left petal.
        private static List<Vector2> PetalOutline()
        {
            var line = new List<Vector2>();
            for (int i = 0; i <= 256; i++)
            {
                float angle = Mathf.PI * 1.1f + Mathf.PI * 2 * i / 256;
                float radius = 124 * (.8f - .2f * Mathf.Sin(5 * angle));
                line.Add(new Vector2(394 + Mathf.Cos(angle) * radius, 388 + Mathf.Sin(angle) * radius * .95f));
            }
            return line;
        }

        // GUIUtility.RotateAroundPivot puts the pivot in the wrong place once GUI.matrix is scaled,
        // so rotations are composed onto the canvas matrix directly.
        private static void Rotate(float degrees, Vector2 pivot)
        {
            GUI.matrix *= Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, degrees), Vector3.one) * Matrix4x4.Translate(-pivot);
        }

        private static void DrawShapeLine(Vector2 from, Vector2 to, float width, Color color)
        {
            Matrix4x4 original = GUI.matrix;
            Vector2 edge = to - from;
            Rotate(Mathf.Atan2(edge.y, edge.x) * Mathf.Rad2Deg, from);
            Fill(new Rect(from.x, from.y - width / 2, edge.magnitude + 1, width), color);
            GUI.matrix = original;
        }

        private static void Dashed(IReadOnlyList<Vector2> points, int first, float dash, float gap, float width, Color color)
        {
            float travelled = 0;
            for (int i = Mathf.Max(0, first); i < points.Count - 1; i++)
            {
                Vector2 a = points[i], b = points[i + 1];
                float length = Vector2.Distance(a, b), t = 0;
                while (t < length)
                {
                    float within = travelled % (dash + gap);
                    float run = Mathf.Min(within < dash ? dash - within : dash + gap - within, length - t);
                    if (within < dash) DrawShapeLine(Vector2.Lerp(a, b, t / length), Vector2.Lerp(a, b, (t + run) / length), width, color);
                    t += run;
                    travelled += run;
                }
            }
        }

        // The piece being dragged: the same plain dot as the Figma start point.
        private void DragHandle(Vector2 point, Color color) => Circle(point, 8, color);

        // A drag line with a done segment, the remaining dashes and both end dots.
        private void DragLine(Vector2 a, Vector2 b, float done, Color doneColor, float doneWidth)
        {
            Vector2 reached = Vector2.Lerp(a, b, Mathf.Clamp01(done));
            if (done > 0) DrawShapeLine(a, reached, doneWidth, doneColor);
            Dashed(new[] { reached, b }, 0, 6, 7, 3.2f, BakeGuide);
            Circle(new Vector2(b.x + 12, b.y), 8, BakeEnd);
        }

        private void DrawTechniqueGame()
        {
            int game = System.Array.Find(TechniqueOrder, t => (pendingTechniqueGames & t) != 0);
            string help = game switch
            {
                Fermentation => "반죽이 표시선까지 부풀면 덮개를 열어요.",
                ButterFold => "왼쪽 반죽을 잡고 버터 위 가운데까지 밀어 접어요.",
                SweetFilling => "짤주머니를 누른 채 왼쪽에서 오른쪽으로 크림을 채워요.",
                _ => "분무기를 누른 채 빵 위를 왼쪽에서 오른쪽으로 천천히 훑어요."
            };
            // Technique bits follow the order of the Techniques names.
            BakeLabel(46, 149, 520, 40, Techniques[game switch { Fermentation => 0, CrispBake => 1, ButterFold => 2, _ => 3 }], bakeHeading);
            switch (game)
            {
                case Fermentation: DrawFermentation(); break;
                case ButterFold: DrawButterFold(); break;
                case SweetFilling: DrawSweetFilling(); break;
                default: DrawCrispBake(); break;
            }
            StageHint(help, game == Fermentation);
        }

        private void DrawFermentation()
        {
            const float low = .68f, high = .84f, bottom = 521, doughTop = 183;
            float rise = (Now - stageTime) * (.2f + bakeRecipe * .01f);
            // The whole cloche grows from its plate; at rise .76 the dough top meets the dashed line.
            float scale = .72f + .37f * Mathf.Min(rise, 1.05f);
            Art("proof", P(399.5f - 176.5f * scale, bottom - 310 * scale, 353 * scale, 310 * scale));
            float line = bottom - doughTop * (.72f + .37f * .76f);
            Dashed(new[] { P(231, line), P(567, line) }, 0, 6, 7, 2.6f, BakeGuide);
            if (rise > 1.05f)
            {
                feedback = "너무 부풀어서 꺼졌어요. 다시 발효해요.";
                stageTime = Now;
                return;
            }
            if (!TimingButton(P(31, 602, 738, 50), "덮개 열기 [Space]")) return;
            if (rise >= low && rise <= high)
            {
                FinishTechnique(Fermentation);
                return;
            }
            feedback = rise < low ? "아직 덜 부풀었어요. 다시 발효해요." : "너무 늦었어요. 다시 발효해요.";
            stageTime = Now;
        }

        private void DrawButterFold()
        {
            const float lineY = 381, left = 183, right = 614, lowest = .45f, highest = .88f;
            Art("tech_3", P(207, 241, 384, 280));
            Vector2 a = P(left, lineY), b = P(right, lineY), handle = P(171, lineY);
            if (pointerDown && Vector2.Distance(pointer, handle) <= 26)
            {
                shapeStart = pointer;
                feedback = "";
                pointerDown = false;
            }
            float fold = shapeStart.HasValue ? Mathf.InverseLerp(a.x, b.x, pointer.x) : 0;
            DragLine(a, b, fold, BakeDone, 7);
            if (shapeStart.HasValue) DragHandle(new Vector2(Mathf.Lerp(a.x, b.x, fold), a.y), BakeStart);
            else Circle(handle, 10, BakeStart);
            if (!shapeStart.HasValue || !pointerUp) return;
            pointerUp = false;
            shapeStart = null;
            if (fold >= lowest && fold <= highest && Mathf.Abs(pointer.y - a.y) < 60) FinishTechnique(ButterFold);
            else feedback = "버터 위에서 놓아야 반죽이 접혀요.";
        }

        private void DrawSweetFilling()
        {
            const float lineY = 396, left = 161, right = 626;
            const int segments = 12;
            Art("tech_5", P(212, 222, 383, 310));
            Vector2 a = P(left, lineY), b = P(right, lineY), handle = P(148, lineY);
            if (pointerDown && Vector2.Distance(pointer, handle) <= 26)
            {
                shapeStart = pointer;
                shapeCheckpoint = 0;
                feedback = "";
                pointerDown = false;
            }
            if (shapeStart.HasValue)
            {
                if (Mathf.Abs(pointer.y - a.y) > 29)
                {
                    shapeStart = null;
                    shapeCheckpoint = 0;
                    feedback = "반죽 가운데 선을 따라 다시 채워요.";
                }
                else
                {
                    int reached = Mathf.FloorToInt(Mathf.InverseLerp(a.x, b.x - 12, pointer.x) * segments);
                    if (reached > shapeCheckpoint + 3)
                    {
                        shapeStart = null;
                        shapeCheckpoint = 0;
                        feedback = "선의 왼쪽 끝부터 천천히 채워요.";
                    }
                    else shapeCheckpoint = Mathf.Max(shapeCheckpoint, reached);
                }
            }
            float filled = shapeCheckpoint / (float)segments;
            DragLine(a, b, filled, C("#EE97A0"), 14);
            if (shapeCheckpoint > 0 || shapeStart.HasValue) DragHandle(new Vector2(Mathf.Lerp(a.x, b.x, filled), a.y), C("#E26F7C"));
            else Circle(handle, 10, C("#E26F7C"));
            if (!pointerUp || !shapeStart.HasValue) return;
            pointerUp = false;
            shapeStart = null;
            if (shapeCheckpoint == segments) FinishTechnique(SweetFilling);
            else
            {
                shapeCheckpoint = 0;
                feedback = "오른쪽 끝까지 채운 뒤 마우스를 놓아요.";
            }
        }

        private void DrawCrispBake()
        {
            const int segments = 10;
            // Baguette, round loaf (also the stand-in for other breads) and the star garnish.
            int art = bakeRecipe is 1 or 7 ? bakeRecipe : 2;
            Rect bread = art switch { 1 => new Rect(192, 336, 403, 120), 7 => new Rect(274, 286, 250, 232), _ => new Rect(276, 276, 294, 265) };
            (float left, float right, float lineY, float startX) = art switch { 1 => (185f, 602f, 396f, 176f), 7 => (237f, 560f, 408f, 228f), _ => (240f, 601f, 408f, 239f) };
            Art("tech_" + art, P(bread));
            Vector2 a = P(left, lineY), b = P(right, lineY);
            // The sprayer sits up-left of where its mist lands.
            Vector2 offset = new(-91, -127);
            Rect resting = new(P(startX, lineY) + offset, new Vector2(190, 121));
            if (pointerDown && resting.Contains(pointer))
            {
                shapeStart = pointer;
                shapeCheckpoint = 0;
                shapeOutsideSince = Now;
                feedback = "";
                pointerDown = false;
            }
            if (shapeStart.HasValue)
            {
                bool overBread = Mathf.Abs(pointer.y - a.y) < 70 && pointer.x > a.x - 30;
                int reached = Mathf.FloorToInt(Mathf.InverseLerp(a.x, b.x - 6, pointer.x) * segments);
                // shapeOutsideSince holds the time the last segment was wetted, to catch rushed sprays.
                if (!overBread) { if (shapeCheckpoint > 0) Fail("빵 위를 벗어났어요. 분무기를 다시 잡아요."); }
                else if (reached > shapeCheckpoint + 1 || (reached > shapeCheckpoint && Now - shapeOutsideSince < .09f))
                    Fail("너무 빨라요. 천천히 고르게 뿌려요.");
                else if (reached > shapeCheckpoint)
                {
                    shapeCheckpoint = reached;
                    shapeOutsideSince = Now;
                }
            }
            float wet = shapeCheckpoint / (float)segments;
            for (float x = a.x; x < Mathf.Lerp(a.x, b.x, wet); x += 14)
                Circle(new Vector2(x, a.y + Mathf.Sin(x * .7f) * 16), 5, new Color(.6f, .82f, .9f, .45f));
            DragLine(a, b, wet, BakeDone, 7);
            Art("sprayer", shapeStart.HasValue ? new Rect(pointer + offset, new Vector2(190, 121)) : resting);
            if (!pointerUp || !shapeStart.HasValue) return;
            pointerUp = false;
            shapeStart = null;
            if (shapeCheckpoint >= segments) FinishTechnique(CrispBake);
            else Fail("오른쪽 끝까지 뿌린 뒤 마우스를 놓아요.");

            void Fail(string message)
            {
                shapeStart = null;
                shapeCheckpoint = 0;
                feedback = message;
            }
        }

        private void DrawOven()
        {
            bool star = bakeRecipe == 7 && shapes == 2, flower = bakeRecipe == 7 && shapes == 3;
            StageHeader(star ? "별 장식 굽기" : flower ? "꽃 반죽 굽기" : "오븐 타이밍",
                (star ? "별 장식 " : flower ? "꽃 반죽 " : "") + $"성공 {ovenHits} / {OvenChecks}");
            Vector2 center = P(400, 378);
            float roundProgress = ovenHits / (OvenChecks - 1f);
            float speed = (.39f + bakeRecipe * .018f + ovenHits * .072f) * Mathf.Lerp(1f, .65f, roundProgress);
            float rotation = (Now - stageTime) * speed;
            float phase = Mathf.Repeat(rotation, 1);
            float target = .28f + (ovenHits * 3 + stageMisses + shapes) % 6 * .085f;
            float tolerance = .083f - bakeRecipe * .0014f - ovenHits * .004f;
            Art("oven_body", P(176, 262, 452, 253));
            Art("dial_face", P(263, 241, 274, 274));
            for (float p = target - tolerance; p <= target + tolerance; p += .004f)
                Circle(center + DialPoint(p) * 104, 9, new Color(.62f, .78f, .55f, .95f));
            // The exported needle already leans 19.3 degrees clockwise from twelve o'clock.
            Matrix4x4 original = GUI.matrix;
            Rotate(phase * 360 - 19.3f, center);
            Art("dial_needle", P(263, 241, 274, 274));
            GUI.matrix = original;
            StageHint("바늘이 초록 구간에 들어오면 Space를 눌러요.");
            if (rotation >= 1.12f) CheckOven(false);
            else if (TimingButton(P(31, 602, 738, 50), "오븐 확인 [Space]"))
                CheckOven(Mathf.Abs(phase - target) <= tolerance);
        }

        private static Vector2 DialPoint(float phase)
        {
            float angle = phase * 2 * Mathf.PI;
            return new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
        }

        private void DrawResult()
        {
            string heading = result < 0 ? FailedBreads[-1 - result] : result == bakeRecipe ? "레시피 획득 성공" : Recipes[result].Name + " 완성";
            BakeLabel(46, 149, 520, 40, heading, bakeHeading);
            if (result >= 0) Art("result_" + result, P(ResultArt[result]));
            else
            {
                // Failed bakes reuse the dough art, scorched.
                Color previous = GUI.color;
                GUI.color = new Color(.55f, .44f, .4f);
                Art("knead_dough_" + bakeRecipe, P(297, 300, 205, 173));
                GUI.color = previous;
            }
            string description = practicing
                ? result == bakeRecipe ? $"연습 성공! {Josa(Recipes[bakeRecipe].Name, "을", "를")} 완성했어요."
                    : "연습 결과가 목표 레시피와 달라요. 재료와 기술을 다시 확인해요."
                : result < 0
                ? "퐁! 엉뚱한 빵이 나왔어요. 실패작은 도감에 기록했어요. 의뢰 힌트와 재료를 다시 확인해요."
                : OnMission ? "몰래 굽기에 성공했어요. 들키지 않게 빠져나가요."
                : bakeRecipe == 7 ? "바삭한 별을 꽃 반죽 위에 올렸어요. 작업대에서 별꽃빵을 진열해요."
                : "갓 구운 빵을 의뢰인에게 전해요.";
            BakeLabel(54, 544, 689, 56, description, bakeHint);
            bool retry = result < 0 || (practicing && result != bakeRecipe);
            if (BakeButton(P(31, 602, 738, 50), retry ? "다시 만들기" : "탐험으로 돌아가기"))
            {
                if (retry) { ClearResultModel(); ResetBake(); }
                else CloseOverlay();
            }
        }

        // Explore quest card, drawn from the Figma frame "마을 탐험" (card 362x108 at 24,22).
        private void DrawQuestCard()
        {
            if (bakeTitle == null) SetupBakeStyles();
            Art("quest_card", new Rect(22, 20, 366, 112));
            GUI.Label(new Rect(39, 34, 194, 23), RoomName(room), questRoom);
            GUI.Label(new Rect(178, 34, 194, 23), Finished ? "가게 오픈" : $"이야기 {progress.quest + 1:00} / 08", questStory);
            GUI.Label(new Rect(38, 64, 282, 38), Finished ? HomeName : progress.prologue ? Current.Name : "첫 편지", questName);
            GUI.Label(new Rect(38, 98, 321, 30), Objective(), questGoal);
        }

        // Pause menu buttons: the Figma green and rose button art behind a centred caption.
        private bool MenuButton(string art, Rect rect, string caption)
        {
            bool hovered = rect.Contains(pointer);
            Color previous = GUI.color;
            if (hovered) GUI.color = new Color(1, .96f, .9f);
            SlicedArt(art, new Rect(rect.x - 2, rect.y - 2, rect.width + 4, rect.height + 5), 10);
            GUI.color = previous;
            GUI.Label(new Rect(rect.x, rect.y + 2, rect.width, rect.height - 2), caption, menuButton);
            return Clicked(rect, hovered);
        }

        // Walk stamp game, drawn from the Figma frame "산책 도장" (panel 954x565 at 163,78).
#if UNITY_EDITOR
        // TEMP: screenshot hook.
        private void DebugStamp(int done)
        {
            int[] keys = { 0, 1, 2, 3, 0 };
            keys.CopyTo(stampSequence, 0);
            stampProgress = done;
            feedback = "";
            mode = ScreenMode.Stamp;
        }
#endif

        private void DrawStampGame()
        {
            if (bakeTitle == null) SetupBakeStyles();
            Vector2 o = new(163, 78);
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(.16f, .1f, .08f, .25f));
            Art("stamp_panel", new Rect(o.x - 2, o.y - 2, 958, 569));
            GUI.Label(new Rect(o.x + 36, o.y + 23, 882, 48), "산책 도장", stampTitle);
            Art("stamp_board", new Rect(o.x + 86, o.y + 109, 781, 247));
            GUI.Label(new Rect(o.x + 11, o.y + 373, 934, 31), string.IsNullOrEmpty(feedback) ? "순서대로 방향키(WASD)를 눌러요." : feedback, stampHint);
            for (int i = 0; i < stampSequence.Length; i++)
            {
                Rect key = new(o.x + 118 + i * 160, o.y + 423, 78, 78);
                Art(i == stampProgress ? "stamp_key_orange" : "stamp_key_green", new Rect(key.x - 2, key.y - 2, 82, 83));
                Matrix4x4 original = GUI.matrix;
                Rotate(StampArrowAngles[stampSequence[i]], key.center);
                Art("stamp_arrow", new Rect(key.center.x - 21.5f, key.center.y - 21.5f, 43, 43));
                GUI.matrix = original;
            }
            Rect close = new(o.x + 924, o.y - 14, 38, 38);
            Art("btn_close", close);
            if (Clicked(close, close.Contains(pointer))) CloseOverlay();
        }

        // Pause and restart, drawn from the Figma page "전체 UI · 메뉴".
        private void DrawPause()
        {
            if (bakeTitle == null) SetupBakeStyles();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(.16f, .1f, .08f, .25f));
            Art("pause_panel", new Rect(406, 202, 468, 289));
            GUI.Label(new Rect(438, 230, 404, 45), "일시 정지", menuTitle);
            if (MenuButton("menu_btn_green", new Rect(438, 312, 404, 47), "계속하기 [Esc]")) CloseOverlay();
            else if (MenuButton("menu_btn_rose", new Rect(438, 377, 404, 47), "처음부터 다시 시작")) mode = ScreenMode.Restart;
        }

        private void DrawRestart()
        {
            if (bakeTitle == null) SetupBakeStyles();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(.16f, .1f, .08f, .25f));
            Art("restart_panel", new Rect(286, 202, 708, 289));
            GUI.Label(new Rect(318, 230, 644, 45), "처음부터 다시 시작할까요?", menuTitle);
            GUI.Label(new Rect(316, 332, 648, 29), "현재 이야기 진행, 소품, 펫과 레시피 기록이 초기화돼요.", menuDescription);
            if (MenuButton("menu_btn_green", new Rect(318, 395, 210, 47), "취소")) mode = ScreenMode.Pause;
            else if (MenuButton("menu_btn_rose", new Rect(730, 395, 230, 47), "처음부터 시작")) RestartStory();
        }

        // Opening name screens, drawn from the Figma page "전체 UI · 메뉴" (panel 900x414 at 190,141).
        private static Rect N(float x, float y, float w, float h) => new(190 + x, 141 + y, w, h);

        private void DrawNaming(float scale, Vector2 padding)
        {
            if (bakeTitle == null) SetupBakeStyles();
            bool shopStep = nameField == 1;
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(.16f, .1f, .08f, .25f));
            Art("name_panel", N(-2, -2, 904, 418));
            GUI.Label(N(42, 31, 816, 56), shopStep ? $"와, {nameInputs[0]}! 좋은 이름이네요." : "반가워요!", shopStep ? nameTitleShop : nameTitle);
            GUI.Label(N(50, 116, 800, 31), shopStep ? "이제 오래 비어 있던 이 빵집의 이름을 지어 볼까요?" : "오래 비어 있던 작은 빵집에 새 주인이 찾아왔어요.", nameSubtitle);
            GUI.Label(N(82, 184, 736, 33), shopStep ? "가게 이름" : "내 이름", nameLabel);
            Art("name_input", N(80, 219, 740, 68));
            string typed = nameInputs[nameField] + imeComposition;
            bool caret = Mathf.Repeat(Now, 1) < .55f;
            GUI.Label(N(101, 234, 564, 35), typed + (caret ? "_" : ""), nameText);
            GUI.Label(N(633, 236, 168, 33), $"{nameInputs[nameField].Length} / {NameLimit}", nameCount);
            Keyboard.current?.SetIMECursorPosition(padding + N(101, 287, 0, 0).position * scale);
            // Figma styles the first step's button as secondary and the shop step's as the main call to action.
            Rect button = shopStep ? N(664, 325, 186, 54) : N(663, 325, 187, 54);
            GUI.enabled = nameInputs[nameField].Trim().Length > 0;
            bool hovered = GUI.enabled && button.Contains(pointer);
            Color previous = GUI.color;
            GUI.color = !GUI.enabled ? new Color(1, 1, 1, .6f) : hovered ? new Color(1, .96f, .9f) : Color.white;
            Art(shopStep ? "name_btn_on" : "name_btn_off", button);
            GUI.color = previous;
            GUI.Label(N(665, 335, 182, 33), shopStep ? "시작하기 [Enter]" : "다음 [Enter]", nameButton);
            bool confirm = Clicked(button, hovered);
            GUI.enabled = true;
            if (confirm) ConfirmNaming();
        }

        // Cafe fold lesson, drawn from the Figma page "전체 UI · 구름카페 버터 층 접기" (panel 840x476 at 220,122).
        private static readonly Vector2 FoldOrigin = new(220, 122);
        private static readonly string[] FoldSteps = { "버터 올리기", "왼쪽 접기", "오른쪽 접기", "밀대 3겹", "밀대 9겹", "완성 27겹" };
        private static readonly string[] FoldHints =
        {
            "버터를 반죽 가운데로 옮겨요.",
            "왼쪽 반죽을 가운데로 접어요.",
            "오른쪽 반죽을 가운데로 접어요.",
            "밀대를 움직여 반죽을 펴요.",
            "한 번 더 밀어 결을 고르게 만들어요.",
            "27겹의 버터 층이 완성됐어요."
        };
        // Stage art for the left fold, right fold, both rolls and the finished sheet.
        private static readonly Rect[] FoldStageArt =
            { default, new(276,179,257,172), new(281,179,248,172), new(309,166,193,198), new(289,166,233,198), new(256,166,245,198) };

        private static Rect F(float x, float y, float w, float h) => new(FoldOrigin.x + x, FoldOrigin.y + y, w, h);
        private static Rect F(Rect r) => F(r.x, r.y, r.width, r.height);
        private static Vector2 F(float x, float y) => FoldOrigin + new Vector2(x, y);

        private void DrawPuzzle()
        {
            if (bakeTitle == null) SetupBakeStyles();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(.16f, .1f, .08f, .25f));
            Art("fold_panel", F(-2, -2, 844, 480));
            GUI.Label(F(28, 24, 560, 46), "구름카페 시식 행사", foldTitle);
            GUI.Label(F(29, 83, 784, 25), string.IsNullOrEmpty(feedback) ? FoldHints[puzzleIndex] : feedback, foldHint);
            Art("fold_board", F(24, 122, 792, 271));
            int layers = puzzleIndex < 2 ? 1 : puzzleIndex <= 3 ? 3 : puzzleIndex == 4 ? 9 : 27;
            GUI.Label(F(45, 141, 94, 29), $"{layers}겹", foldLayer);
            for (int i = 0; i < FoldSteps.Length; i++)
            {
                Art(i == puzzleIndex ? "fold_tab_active" : i < puzzleIndex ? "fold_tab_done" : "fold_tab_todo", F(24 + i * 132, 410, 130, 43));
                GUI.Label(F(26 + i * 132, 412, 126, 39), FoldSteps[i], foldTab);
            }

            switch (puzzleIndex)
            {
                case 0: DrawButter(); break;
                case 1: DrawFlap(F(286, 265), F(404, 265)); break;
                case 2: DrawFlap(F(522, 265), F(406, 265)); break;
                default: DrawRolling(); break;
            }

            if (puzzleIndex == 5 && Now - foldDoneAt > 1.2f)
            {
                progress.puzzle = progress.accepted = true;
                Save();
                Show(Current.Hint + "\n\n접기 기술을 익혔어요. 작업대로 가요!");
            }

            void DrawButter()
            {
                // The visible butter block sits centred at (44, 84) inside its 88x172 crop.
                Rect resting = F(221, 179, 88, 172), target = F(423, 231, 96, 62);
                Vector2 middle = new(44, 84);
                Art("fold_dough", F(309, 179, 280, 172));
                Dashed(new[] { new Vector2(target.x, target.y), new Vector2(target.xMax, target.y), new Vector2(target.xMax, target.yMax),
                    new Vector2(target.x, target.yMax), new Vector2(target.x, target.y) }, 0, 5, 4, 1.5f, C("#AA8B62"));
                if (pointerDown && new Rect(resting.x, resting.y + 36, resting.width, 96).Contains(pointer))
                {
                    shapeStart = pointer - resting.position;
                    feedback = "";
                    pointerDown = false;
                }
                Rect piece = shapeStart.HasValue ? new Rect(pointer - shapeStart.Value, resting.size) : resting;
                Art("fold_butter", piece);
                if (!pointerUp || !shapeStart.HasValue) return;
                pointerUp = false;
                shapeStart = null;
                if (Vector2.Distance(piece.position + middle, target.center) < 30)
                {
                    puzzleIndex = 1;
                    feedback = "좋아요! 버터가 딱 맞게 올라갔어요.";
                }
                else feedback = "점선 칸 안에 버터를 놓아요.";
            }

            // Drags one edge of the dough to the middle; the right flap runs from right to left.
            void DrawFlap(Vector2 edge, Vector2 middle)
            {
                bool fromRight = edge.x > middle.x;
                Art("fold_stage_" + puzzleIndex, F(FoldStageArt[puzzleIndex]));
                if (pointerDown && Vector2.Distance(pointer, edge) <= 30)
                {
                    shapeStart = pointer;
                    feedback = "";
                    pointerDown = false;
                }
                float fold = shapeStart.HasValue ? Mathf.InverseLerp(edge.x, middle.x, pointer.x) : 0;
                Vector2 reached = Vector2.Lerp(edge, middle, fold);
                if (fold > 0) DrawShapeLine(edge, reached, 7, BakeDone);
                Dashed(new[] { reached, middle }, 0, 6, 7, 3.2f, BakeGuide);
                Circle(middle, 8, BakeEnd);
                if (shapeStart.HasValue) DragHandle(reached, BakeStart);
                else Circle(edge, 10, BakeStart);
                if (!pointerUp || !shapeStart.HasValue) return;
                pointerUp = false;
                shapeStart = null;
                if (fold > .8f)
                {
                    puzzleIndex++;
                    feedback = fromRight ? "세 겹 완성! 이제 밀대로 펴요." : "좋아요! 반대쪽도 덮어요.";
                }
                else feedback = "버터 위 가운데까지 끌어서 덮어요.";
            }

            // Pressure follows how fast the pin moves; only the green band stretches the dough.
            void DrawRolling()
            {
                // The green band matches the Figma success zone (28x49 on the 145px gauge).
                const float strokeLength = 700, low = .35f, high = .69f, burst = .9f;
                Rect sheet = F(FoldStageArt[puzzleIndex]);
                if (puzzleIndex == 5)
                {
                    Art("fold_stage_5", sheet);
                    return;
                }
                // The pin was cut out of the Figma art (fold_pin_N) and the dough under it filled in (fold_sheet_N).
                float pinWidth = puzzleIndex == 3 ? 40 : 38.5f;
                float left = F(puzzleIndex == 3 ? 328 : 308, 0).x, right = F(puzzleIndex == 3 ? 483 : 502, 0).x;
                Rect pin = new(foldPinX - pinWidth / 2, sheet.y, pinWidth, sheet.height);
                if (pointerDown && new Rect(pin.x - 15, pin.y, pin.width + 30, pin.height).Contains(pointer))
                {
                    shapeStart = pointer;
                    pointerDown = false;
                }
                if (pointerUp) shapeStart = null;
                float speed = 0;
                if (shapeStart.HasValue)
                {
                    float next = Mathf.Clamp(pointer.x, left, right);
                    speed = Mathf.Abs(next - foldPinX) / Mathf.Max(Time.unscaledDeltaTime, .001f);
                    foldPinX = next;
                }
                foldPressure = Mathf.Lerp(foldPressure, speed / 900, 1 - Mathf.Exp(-10 * Time.unscaledDeltaTime));
                if (shapeStart.HasValue && puzzleIndex < 5)
                {
                    if (foldPressure > burst)
                    {
                        puzzleIndex = 3;
                        foldRolled = foldPressure = 0;
                        shapeStart = null;
                        feedback = "버터가 새어 나왔어요! 다시 접어서 살살 밀어요.";
                    }
                    else if (foldPressure > high) feedback = "너무 세요! 살살 밀어요.";
                    else if (foldPressure >= low)
                    {
                        feedback = "좋아요, 그대로 밀어요.";
                        foldRolled += speed * Time.unscaledDeltaTime;
                        if (foldRolled >= strokeLength)
                        {
                            foldRolled = 0;
                            if (++puzzleIndex == 5)
                            {
                                foldDoneAt = Now;
                                shapeStart = null;
                                feedback = "결 27겹 완성!";
                            }
                        }
                    }
                    else feedback = "조금 더 힘 있게 밀어요.";
                }
                int stage = Mathf.Min(puzzleIndex, 4);
                Art("fold_sheet_" + stage, sheet);
                Art(puzzleIndex == 5 ? "fold_stage_5" : "fold_pin_" + stage, puzzleIndex == 5 ? sheet : new Rect(foldPinX - pinWidth / 2, sheet.y, pinWidth, sheet.height));
                if (puzzleIndex >= 5) return;
                Fill(new Rect(left, F(0, 372).y, (right - left) * foldRolled / strokeLength, 6), BakeDone);
                // Figma gauge: cream track, green success zone overhanging it, and the knead-bar needle laid flat.
                Rect track = F(750, 188, 22, 145);
                Art("fold_gauge", F(749, 187, 24, 147));
                SlicedArt("fold_zone", new Rect(track.x - 3, track.y + track.height * (1 - high), 28, track.height * (high - low)), 5);
                Vector2 needle = new(track.center.x, track.y + track.height * (1 - Mathf.Clamp01(foldPressure)));
                Matrix4x4 original = GUI.matrix;
                Rotate(90, needle);
                Art("knead_needle", new Rect(needle.x - 4, needle.y - 20, 8, 40));
                GUI.matrix = original;
            }
        }
    }
}
