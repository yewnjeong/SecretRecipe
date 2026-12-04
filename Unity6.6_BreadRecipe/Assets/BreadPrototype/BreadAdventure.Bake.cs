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
            new(0,0,355,355), new(0,0,355,355), new(226,202f,68,49.1f), new(196,146.2f,77,66.7f),
            new(164,213.4f,81,74f), new(218,105.5f,48,38.1f), new(252,258,48,35), new(240,160,60,34)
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
            menuTitle, menuButton, menuDescription, questRoom, questStory, questName, questGoal;
        private float kneadPulse = -10;

        private void SetupBakeStyles()
        {
            // Gaegu (OFL) is the Figma font; sizes and weights follow the Figma text layers.
            Font bold = Resources.Load<Font>("Fonts/Gaegu-Bold"), regular = Resources.Load<Font>("Fonts/Gaegu-Regular");
            if (bold == null) bold = koreanFont;
            if (regular == null) regular = bold;
            bakeBold = bold;
            bakeRegular = regular;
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

        // The step's bottom button (layer "button"), also pressed with Space.
        private bool TimingButton(string caption)
        {
            bool clicked = BButton("button", new Rect(31, 602, 738, 50), caption, true);
            if (!timingPressed) return clicked;
            timingPressed = false;
            return true;
        }

        // Spiral notebook from the UI editor's "굽기 (레시피 노트)" screen, with the steps as side tabs.
        private static readonly Rect RecipeNotebook = new(310, 36, 709, 647);
        // Each step's screen was laid out on the wide Figma panel; that area (panel coordinates) is scaled
        // down to fit the notebook page under the title.
        private static readonly Rect BakeContent = new(26, 145, 748, 515), NotebookPage = new(384, 165, 495, 440);

        private void DrawBake()
        {
            if (bakeTitle == null) SetupBakeStyles();
            Recipe recipe = Recipes[bakeRecipe];
            DrawBakeBackdrop();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(.16f, .1f, .08f, .25f));
            // The notebook, title and tabs come from the editor screen "굽기 · 공통 틀" (canvas coordinates).
            Rect notebook = UiLayout.Rect(BakeFrame, "notebook", RecipeNotebook);
            Art("recipe_notebook", notebook);
            if (UiLayout.Find(BakeFrame, "title") is UiLayout.Layer title) LayerLabel(title.Rect, Josa(recipe.Name, "을", "를") + " 만들자!", bakeTitle, title, 1);
            else FitText(new Rect(398, 106, 430, 52), Josa(recipe.Name, "을", "를") + " 만들자!", bakeTitle);
            // The current step's tab is white, the others yellow.
            for (int i = 0; i < StepNames.Length; i++)
            {
                bool current = i == (int)step;
                Rect tab = UiLayout.Rect(BakeFrame, "tab_" + i, new Rect(893, 120 + i * 70, 126, 71));
                Art(current ? "recipe_tab_on" : "recipe_tab_off", tab);
                Rect words = UiLayout.Rect(BakeFrame, "tab_text_" + i, new Rect(tab.x + 8, tab.y + 3, 104, 64));
                FitText(words, StepNames[i], current ? bakeTabActive : bakeTab);
            }
            // The close button is painted on the notebook, so it moves and scales with it.
            float kx = notebook.width / RecipeNotebook.width, ky = notebook.height / RecipeNotebook.height;
            Rect close = new(notebook.x + (840 - RecipeNotebook.x) * kx, notebook.y + (78 - RecipeNotebook.y) * ky, 48 * kx, 46 * ky);
            if (Clicked(close, close.Contains(pointer)))
            {
                CloseOverlay();
                return;
            }

            bakeScreen = BakeScreen(recipe);
            float scale = Mathf.Min(NotebookPage.width / BakeContent.width, NotebookPage.height / BakeContent.height);
            Vector2 from = P(BakeContent.x, BakeContent.y);
            Vector2 to = new(NotebookPage.center.x - BakeContent.width * scale / 2, NotebookPage.center.y - BakeContent.height * scale / 2);
            Vector2 offset = to - from * scale;
            bakeOffset = offset;
            bakeScale = scale;
            Matrix4x4 screen = GUI.matrix;
            Vector2 canvasPointer = pointer;
            // Draw the step in its own coordinates; the pointer is mapped the same way so clicks and drags line up.
            GUI.matrix = screen * Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1));
            pointer = (canvasPointer - offset) / scale;
            try
            {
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
            finally
            {
                GUI.matrix = screen;
                pointer = canvasPointer;
            }
        }

        // The village picture behind the notebook (the editor's preview background), covering the whole
        // window so the room around the work bench doesn't show through.
        private void DrawBakeBackdrop()
        {
            // In a shop the shop itself is the backdrop (the camera frames it, see FitRoomView).
            if (room != Room.Village) return;
            if (!bakeArt.TryGetValue("bake_backdrop", out Texture2D backdrop))
                bakeArt["bake_backdrop"] = backdrop = Resources.Load<Texture2D>("BakeUI/bake_backdrop");
            if (backdrop == null) return;
            Matrix4x4 keep = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), backdrop, ScaleMode.ScaleAndCrop);
            GUI.matrix = keep;
        }

        // ---------- UI editor hookup ----------
        // Every step is laid out in the UI layout editor: "굽기 1 · 재료 고르기" ... "굽기 6 · 실패작", drawn over
        // "굽기 · 공통 틀" (UI_Editor/tools/make_bake_screens.py made them). Layers live on the 1280x720 canvas while a
        // step is drawn in panel coordinates scaled into the notebook, so B() carries a layer back through that scale.
        // Missing layers fall back to the panel rects below.
        private const string BakeFrame = "bake_frame";
        private string bakeScreen;
        private Vector2 bakeOffset;
        private float bakeScale = 1;
        [System.NonSerialized] private Font bakeBold, bakeRegular;

        private int CurrentTechniqueGame => System.Array.Find(TechniqueOrder, t => (pendingTechniqueGames & t) != 0);

        private string BakeScreen(Recipe recipe) => step switch
        {
            Step.Ingredients => recipe.Techniques == 0 ? "bake_ingredients" : bakeRecipe == 7 ? "bake_ingredients_star" : OwnScreen("bake_ingredients_tech_" + bakeRecipe, "bake_ingredients_tech"),
            Step.Knead => "bake_knead",
            Step.Shape => OwnScreen(ShapeGarnish ? "bake_shape_star" : bakeRecipe == 0 ? "bake_shape" : "bake_shape_" + bakeRecipe, "bake_shape"),
            Step.Technique => CurrentTechniqueGame switch
            {
                Fermentation => "bake_ferment", ButterFold => "bake_butter", SweetFilling => "bake_filling",
                _ => OwnScreen(CrispPicture == 1 ? "bake_crisp_baguette" : CrispPicture == 7 ? "bake_crisp_star" : "bake_crisp", "bake_crisp")
            },
            Step.Oven => "bake_oven",
            _ => result < 0 ? "bake_result_fail" : "bake_result"
        };

        // Shaping and spraying have a screen per bread picture in the editor; older layouts fall back to the shared one.
        private static string OwnScreen(string key, string shared) => UiLayout.HasScreen(key) ? key : shared;
        private bool OnOwnScreen(string shared) => bakeScreen != shared;
        private bool ShapeGarnish => bakeRecipe == 7 && shapes == 1;
        private int CrispPicture => bakeRecipe is 1 or 7 ? bakeRecipe : 2;

        // The editor's drag guide (layer "guide") in drawing coordinates, or null when the screen has none.
        private Vector2[] EditorGuide(int count = 0)
        {
            Vector2[] canvas = BakeLayer("guide") is { hidden: false } layer ? layer.CanvasPoints() : null;
            if (canvas == null) return null;
            var points = new Vector2[canvas.Length];
            for (int i = 0; i < canvas.Length; i++) points[i] = (canvas[i] - bakeOffset) / bakeScale;
            return count > 0 ? ResampleDrawing(points, count) : points;
        }

        // Evenly spaced points along a polyline that is already in drawing coordinates.
        private static Vector2[] ResampleDrawing(IReadOnlyList<Vector2> line, int count)
        {
            var lengths = new float[line.Count];
            for (int i = 1; i < line.Count; i++) lengths[i] = lengths[i - 1] + Vector2.Distance(line[i - 1], line[i]);
            var points = new Vector2[count];
            int segment = 0;
            for (int i = 0; i < count; i++)
            {
                float distance = lengths[^1] * i / (count - 1);
                while (segment < line.Count - 2 && lengths[segment + 1] < distance) segment++;
                points[i] = Vector2.Lerp(line[segment], line[segment + 1], Mathf.InverseLerp(lengths[segment], lengths[segment + 1], distance));
            }
            return points;
        }

        private UiLayout.Layer BakeLayer(string id) => UiLayout.Find(bakeScreen, id);
        private bool BakeHidden(string id) => BakeLayer(id)?.hidden == true;

        // The layer's rect in panel coordinates, or fallback.
        private Rect B(string id, Rect fallback)
        {
            UiLayout.Layer layer = BakeLayer(id);
            if (layer == null) return fallback;
            Vector2 corner = (new Vector2(layer.x, layer.y) - bakeOffset) / bakeScale - BakeOrigin;
            return new Rect(corner, new Vector2(layer.w, layer.h) / bakeScale);
        }

        // Moves and scales r (panel coordinates) the way the layer was moved from where it started.
        // Used for art that changes per bread (only the first bread is on the layer) and for the drag paths drawn on it.
        private Rect Follow(string id, Rect start, Rect r)
        {
            Rect now = B(id, start);
            float kx = now.width / start.width, ky = now.height / start.height;
            return new Rect(now.x + (r.x - start.x) * kx, now.y + (r.y - start.y) * ky, r.width * kx, r.height * ky);
        }

        // Same for a point in drawing coordinates (panel + BakeOrigin).
        private Vector2 Follow(string id, Rect start, Vector2 point)
        {
            Rect now = B(id, start);
            Vector2 p = point - BakeOrigin;
            return new Vector2(now.x + (p.x - start.x) * now.width / start.width, now.y + (p.y - start.y) * now.height / start.height) + BakeOrigin;
        }

        private void BArt(string id, string art, Rect fallback)
        {
            if (BakeHidden(id)) return;
            WithOpacity(BakeLayer(id), () => Art(art, P(B(id, fallback))));
        }

        // A text layer: place, size, font, colour and alignment from the editor. The words are the game's
        // (names, counters, messages) unless editorWords, for fixed captions the editor may reword.
        private void BText(string id, Rect fallback, GUIStyle style, string text, bool editorWords = false)
        {
            UiLayout.Layer layer = BakeLayer(id);
            if (layer == null || layer.type != "text") { FitText(P(fallback), text, style); return; }
            if (layer.hidden) return;
            Rect r = B(id, fallback);
            LayerLabel(P(r), editorWords && !string.IsNullOrEmpty(layer.text) ? layer.text : text, style, layer, bakeScale);
        }

        // Draws with the layer's lettering; size is divided by scale when drawn inside the scaled step.
        private void LayerLabel(Rect rect, string text, GUIStyle style, UiLayout.Layer layer, float scale)
        {
            if (layer.hidden) return;
            int size = style.fontSize;
            Font font = style.font;
            TextAnchor anchor = style.alignment;
            Color ink = style.normal.textColor;
            if (layer.size > 0) style.fontSize = Mathf.Max(1, Mathf.RoundToInt(layer.size / scale));
            if (layer.font == "bold" && bakeBold != null) style.font = bakeBold;
            else if (layer.font == "regular" && bakeRegular != null) style.font = bakeRegular;
            int column = layer.align == "left" ? 0 : layer.align == "right" ? 2 : 1;
            int row = layer.valign == "top" ? 0 : layer.valign == "bottom" ? 2 : 1;
            style.alignment = (TextAnchor)(row * 3 + column);
            if (!string.IsNullOrEmpty(layer.color) && ColorUtility.TryParseHtmlString(layer.color, out Color color))
                style.normal.textColor = color;
            WithOpacity(layer, () => EditorSizedText(rect, text, style));
            style.fontSize = size;
            style.font = font;
            style.alignment = anchor;
            style.normal.textColor = ink;
        }

        // Keeps the size picked in the UI editor and lays words out like the editor does: wrap inside the box
        // width and spill past the box (by its vertical alignment) instead of shrinking. Only a line that
        // misses by a hair shrinks (≤10%), to absorb font-metric differences between the browser and Unity.
        private static void EditorSizedText(Rect rect, string text, GUIStyle style)
        {
            if (string.IsNullOrEmpty(text) || rect.width <= 1) return;
            var content = new GUIContent(text);
            int size = style.fontSize;
            bool wrap = style.wordWrap;
            style.wordWrap = false;
            if (size > 0 && text.IndexOf('\n') < 0 && style.CalcSize(content).x > rect.width)
            {
                int min = Mathf.RoundToInt(size * .9f);
                while (style.fontSize > min && style.CalcSize(content).x > rect.width) style.fontSize--;
                if (style.CalcSize(content).x > rect.width) style.fontSize = size;
            }
            if (style.CalcSize(content).x > rect.width) style.wordWrap = true;
            float height = style.wordWrap ? style.CalcHeight(content, rect.width) : style.CalcSize(content).y;
            if (height > rect.height)
            {
                int row = (int)style.alignment / 3;
                rect.y -= row == 0 ? 0 : row == 1 ? (height - rect.height) / 2 : height - rect.height;
                rect.height = height;
            }
            GUI.Label(rect, content, style);
            style.fontSize = size;
            style.wordWrap = wrap;
        }

        private static void WithOpacity(UiLayout.Layer layer, System.Action draw)
        {
            Color previous = GUI.color;
            if (layer != null) GUI.color = new Color(previous.r, previous.g, previous.b, previous.a * layer.opacity);
            draw();
            GUI.color = previous;
        }

        // A sliced button; its caption is the layer id + "_text".
        private bool BButton(string id, Rect fallback, string caption, bool editorWords, GUIStyle style = null)
        {
            Rect rect = P(B(id, fallback));
            bool hovered = GUI.enabled && rect.Contains(pointer);
            if (!BakeHidden(id))
            {
                Color previous = GUI.color;
                GUI.color = !GUI.enabled ? new Color(1, 1, 1, .45f) : hovered ? new Color(1, .96f, .9f) : Color.white;
                SlicedArt("btn", rect, 16);
                GUI.color = previous;
            }
            BText(id + "_text", new Rect(fallback.x, fallback.y + 2, fallback.width, fallback.height - 2), style ?? bakeButton, caption, editorWords);
            return Clicked(rect, hovered);
        }

        private void StageHeader(string heading, string counter, bool editorHeading = false)
        {
            BText("heading", new Rect(46, 149, 520, 40), bakeHeading, heading, editorHeading);
            BText("chances", new Rect(585, 156, 164, 25), bakeRight, $"남은 기회 {2 - stageMisses}");
            if (!string.IsNullOrEmpty(counter)) BText("counter", new Rect(226, 189, 346, 28), bakeCounter, counter);
        }

        // Screens with a bottom button keep the hint above it; drag-only screens put it where the button would be.
        // A failure or progress message (feedback) takes the hint's place.
        private void StageHint(string hint, bool aboveButton = true, bool editorWords = false) =>
            BText("hint", aboveButton ? new Rect(54, 544, 689, 56) : new Rect(33, 602, 736, 56), bakeHint,
                string.IsNullOrEmpty(feedback) ? hint : feedback, editorWords && string.IsNullOrEmpty(feedback));

        private void DrawIngredients(Recipe recipe)
        {
            bool choosesTechniques = recipe.Techniques != 0;
            BText("section_left", new Rect(34, 151, 310, 40), bakeSection, "재료 고르기", true);
            BText("section_right", new Rect(385, 151, 369, 40), bakeSection, "담은 재료", true);
            if (!BakeHidden("divider")) Fill(P(B("divider", new Rect(360, 154, 2, 500))), BakeLine);
            // The Figma layout has no hint or technique picker; creative recipes need both, so they squeeze the bowl.
            if (choosesTechniques) BText("recipe_hint", new Rect(385, 190, 385, 50), bakeSmall, recipe.Hint);
            for (int i = 0; i < Ingredients.Length; i++)
            {
                Vector2 corner = new(34 + i % 2 * 164, 202 + i / 2 * 109);
                Rect art = P(B("card_" + i, new Rect(corner.x - 2, corner.y - 2, 157, 105)));
                Rect card = new(art.x + 2, art.y + 2, art.width - 4, art.height - 4);
                bool selected = (ingredientMask & (1 << i)) != 0;
                bool hot = card.Contains(pointer) || dragIngredient == i;
                if (!BakeHidden("card_" + i)) Art(selected ? "card_selected" : hot ? "card_hover" : "card_normal", art);
                BArt("icon_" + i, "icon_" + IngredientArt[i], new Rect(corner.x + 32, corner.y + 7, 90, 63));
                BText("label_" + i, new Rect(corner.x, corner.y + 71, 153, 25), bakeCard, Ingredients[i]);
                if (pointerDown && card.Contains(pointer))
                {
                    if (selected) ingredientMask &= ~(1 << i);
                    else dragIngredient = i;
                    pointerDown = false;
                }
            }

            Rect bowlArea = B("bowl", choosesTechniques ? new Rect(479, 240, 196, 196) : new Rect(394, 191, 355, 355));
            if (choosesTechniques)
            {
                // A bowl laid out over the hint or the technique chips shrinks into the gap between them so it
                // never covers words; a layout that already keeps them apart is drawn as placed.
                float top = BakeHidden("recipe_hint") ? bowlArea.y : B("recipe_hint", new Rect(385, 190, 385, 50)).yMax + 4;
                float bottom = B("tech_title", new Rect(385, 440, 385, 24)).y - 4;
                float side = Mathf.Min(bowlArea.width, bowlArea.height, bottom - top);
                bool overlaps = bowlArea.y < top || bowlArea.yMax > bottom;
                if (overlaps && side > 40)
                    bowlArea = new Rect(bowlArea.center.x - side / 2, top + (bottom - top - side) / 2, side, side);
            }
            Rect bowl = P(bowlArea);
            if (!BakeHidden("bowl")) DrawBowl(bowl, ingredientMask);
            if (dragIngredient >= 0 && bowl.Contains(pointer)) Circle(bowl.center, bowl.width * .47f, new Color(.73f, .85f, .62f, .35f));
            if (dragIngredient >= 0 && pointerUp)
            {
                if (bowl.Contains(pointer)) ingredientMask |= 1 << dragIngredient;
                dragIngredient = -1;
                pointerUp = false;
            }

            if (choosesTechniques) DrawTechniqueChoices();
            BText("feedback", new Rect(382, 640, 387, 26), bakeNote, feedback);
            // Only allow the recipe's exact ingredient set and, when applicable, exact technique set.
            // The player can start kneading with any ingredient/technique selection.
            // The recipe match is evaluated at the result stage; don't disable this button.
            bool start = BButton("button", new Rect(382, 572, 387, 66), "반죽 시작", true, bakeStart);
            if (start)
            {
                feedback = "";
                SetStep(Step.Knead);
            }
            if (dragIngredient >= 0)
                Art("icon_" + IngredientArt[dragIngredient], new Rect(pointer.x - 45, pointer.y - 32, 90, 63));
        }

        // The bowl and what has been put in it. Each ingredient is placed by its editor layer ("bowl_flour" …)
        // relative to the screen's "bowl" layer, so it follows the bowl wherever and however big it is drawn;
        // without layers the built-in spots (BowlLayers, on a 355px bowl) are used.
        private void DrawBowl(Rect bowl, int mask)
        {
            float scale = bowl.width / 355;
            Art("bowl_base", bowl);
            UiLayout.Layer bowlLayer = BakeLayer("bowl");
            foreach (int i in BowlOrder)
            {
                if ((mask & (1 << i)) == 0) continue;
                string id = "bowl_" + IngredientArt[i];
                UiLayout.Layer part = BakeLayer(id);
                if (part is { hidden: true }) continue;
                Rect r = BowlLayers[i];
                Rect place = part != null && bowlLayer is { w: > 0, h: > 0 }
                    ? new Rect(bowl.x + (part.x - bowlLayer.x) / bowlLayer.w * bowl.width, bowl.y + (part.y - bowlLayer.y) / bowlLayer.h * bowl.height,
                        part.w / bowlLayer.w * bowl.width, part.h / bowlLayer.h * bowl.height)
                    : new Rect(bowl.x + r.x * scale, bowl.y + r.y * scale, r.width * scale, r.height * scale);
                WithOpacity(part, () => Art(id, place));
            }
        }

        // Technique chip i: layer "chip_i", its caption layer "chip_text_i".
        private bool BakeChip(int i, Rect fallback, string caption, bool on)
        {
            string id = "chip_" + i;
            Rect rect = P(B(id, fallback));
            bool hovered = rect.Contains(pointer);
            if (!BakeHidden(id))
            {
                Color previous = GUI.color;
                GUI.color = hovered ? new Color(1, .96f, .9f) : Color.white;
                SlicedArt(on ? "tab_done" : "tab_todo", rect, 11);
                GUI.color = previous;
            }
            BText("chip_text_" + i, fallback, bakeNote, caption);
            return Clicked(rect, hovered);
        }

        private void DrawTechniqueChoices()
        {
            if (bakeRecipe == 7)
            {
                BText("tech_title", new Rect(385, 440, 385, 24), bakeSmall, "제조법을 눌러 역할에 맞는 기술을 지정하세요.", true);
                for (int i = 0; i < Roles.Length; i++)
                {
                    int row = i;
                    float y = 466 + i * 24;
                    BText("role_" + i, new Rect(385, y, 120, 22), bakeSmall, Roles[row]);
                    // Each chip keeps its role in view (the role labels are hidden on the editor screen), so the
                    // player always knows which part a chosen technique is for, and an unset chip says so.
                    string technique = roleChoices[row] < 0 ? "기술 고르기" : Techniques[roleChoices[row]];
                    string choice = BakeHidden("role_" + i) ? $"{Roles[row]} · {technique}" : technique;
                    if (BakeChip(i, new Rect(505, y, 265, 22), choice, roleChoices[row] >= 0))
                        roleChoices[row] = roleChoices[row] == 3 ? -1 : roleChoices[row] + 1;
                }
                techniqueMask = 0;
                for (int i = 0; i < roleChoices.Length; i++)
                    if (roleChoices[i] == i) techniqueMask |= 1 << i;
                return;
            }
            BText("tech_title", new Rect(385, 442, 385, 24), bakeSmall, "도감 기술 · 힌트에 맞는 기술을 골라요", true);
            for (int i = 0; i < Techniques.Length; i++)
            {
                int bit = 1 << i;
                if (BakeChip(i, new Rect(412 + i % 2 * 170, 474 + i / 2 * 38, 160, 30), Techniques[i], (techniqueMask & bit) != 0))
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
            StageHeader("반죽하기", $"성공 {kneads} / {required}", true);
            // The green zone and the needle slide along the track; their own layers only set height and width.
            Rect track = B("track", new Rect(77, 227, 644, 21));
            Rect zone = B("zone", new Rect(270, 224, 129, 28)), needle = B("needle", new Rect(395, 219, 8, 40));
            if (!BakeHidden("track")) Art("knead_track", P(track));
            if (!BakeHidden("zone")) Art("knead_zone", P(track.x + track.width * (target - tolerance), zone.y, track.width * 2 * tolerance, zone.height));
            if (!BakeHidden("needle")) Art("knead_needle", P(track.x + track.width * phase - needle.width / 2, needle.y, needle.width, needle.height));
            BArt("bowl", "bowl_base", new Rect(267, 274, 263, 263)); // same bowl as the ingredients step
            // The dough squashes briefly after each good knead.
            float squash = Mathf.Exp(-(Now - kneadPulse) * 7);
            Rect dough = P(Follow("dough", KneadDough[0], KneadDough[bakeRecipe]));
            float width = dough.width * (1 + .08f * squash), height = dough.height * (1 - .07f * squash);
            if (!BakeHidden("dough")) Art("knead_dough_" + bakeRecipe, new Rect(dough.center.x - width / 2, dough.yMax - height, width, height));
            StageHint("바늘이 초록 구간에 들어오면 Space를 눌러요.", true, true);
            if (!TimingButton("반죽하기 [Space]")) return;
            if (Mathf.Abs(phase - target) > tolerance) { FailBakeStage("반죽 타이밍을 놓쳤어요."); return; }
            feedback = "좋아요!";
            kneadPulse = Now;
            if (++kneads == required) SetStep(Step.Shape);
            else stageTime = Now;
        }

        private void DrawShape(Recipe recipe)
        {
            bool garnish = ShapeGarnish;
            const int segments = 64;
            Vector2[] path = ShapePath(garnish);
            float tolerance = ShapeTolerance(shapeCheckpoint / (float)segments);
            Vector2 start = path[0], end = path[segments];
            StageHeader(garnish ? "별 장식 빚기" : recipe.Shape,
                shapeStart.HasValue ? $"성형 {Mathf.RoundToInt(shapeCheckpoint * 100f / segments)}%" : "");
            TrackDragProgress(shapeCheckpoint / (float)segments);
            BouncyArt("art", garnish ? "shape_7b" : "shape_" + bakeRecipe, P(Follow("art", ShapeArtStart(garnish), garnish ? StarArt : ShapeArt[bakeRecipe])));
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

        // The art layer on a bread's own shaping screen shows that bread; on the shared one, the loaf.
        private Rect ShapeArtStart(bool garnish) => OnOwnScreen("bake_shape") ? garnish ? StarArt : ShapeArt[bakeRecipe] : ShapeArt[0];

        private Vector2[] ShapePath(bool garnish)
        {
            if (EditorGuide(65) is Vector2[] edited) return edited;
            shapePaths ??= new[]
            {
                Resample(LoafOutline()), Points(BaguettePath), Points(CampagnePath), Points(CrescentPath),
                Points(ZigzagPath), Points(CakePath), Points(SpiralPath), Resample(PetalOutline()), Points(StarPath)
            };
            // The guide moves with the shaping art layer (laid out on the first bread).
            Vector2[] raw = shapePaths[garnish ? 8 : bakeRecipe], path = new Vector2[raw.Length];
            Rect start = ShapeArtStart(garnish);
            for (int i = 0; i < raw.Length; i++) path[i] = Follow("art", start, raw[i]);
            return path;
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
            int game = CurrentTechniqueGame;
            string help = game switch
            {
                Fermentation => "반죽이 표시선까지 부풀면 덮개를 열어요.",
                ButterFold => "왼쪽 반죽을 잡고 버터 위 가운데까지 밀어 접어요.",
                SweetFilling => "짤주머니를 누른 채 왼쪽에서 오른쪽으로 크림을 채워요.",
                _ => "분무기를 누른 채 빵 위를 왼쪽에서 오른쪽으로 천천히 훑어요."
            };
            // Technique bits follow the order of the Techniques names.
            BText("heading", new Rect(46, 149, 520, 40), bakeHeading, Techniques[game switch { Fermentation => 0, CrispBake => 1, ButterFold => 2, _ => 3 }], true);
            switch (game)
            {
                case Fermentation: DrawFermentation(); break;
                case ButterFold: DrawButterFold(); break;
                case SweetFilling: DrawSweetFilling(); break;
                default: DrawCrispBake(); break;
            }
            StageHint(help, game == Fermentation, true);
        }

        // Each technique's art layer ("art") as it starts out; the drag lines drawn on it follow the layer.
        private static readonly Rect ProofArt = new(223, 211, 353, 310), ButterArt = new(207, 241, 384, 280),
            FillingArt = new(212, 222, 383, 310), CrispArt = new(276, 276, 294, 265), SprayerRest = new(148, 281, 190, 121);

        private void DrawFermentation()
        {
            const float low = .68f, high = .84f, bottom = 521, doughTop = 183;
            float rise = (Now - stageTime) * (.2f + bakeRecipe * .01f);
            // The whole cloche grows from its plate; at rise .76 the dough top meets the dashed line.
            float scale = .72f + .37f * Mathf.Min(rise, 1.05f);
            if (!BakeHidden("art"))
                Art("proof", P(Follow("art", ProofArt, new Rect(399.5f - 176.5f * scale, bottom - 310 * scale, 353 * scale, 310 * scale))));
            float line = bottom - doughTop * (.72f + .37f * .76f);
            Dashed(new[] { Follow("art", ProofArt, P(231, line)), Follow("art", ProofArt, P(567, line)) }, 0, 6, 7, 2.6f, BakeGuide);
            if (rise > 1.05f)
            {
                feedback = "너무 부풀어서 꺼졌어요. 다시 발효해요.";
                stageTime = Now;
                return;
            }
            if (!TimingButton("덮개 열기 [Space]")) return;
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
            BArt("art", "tech_3", ButterArt);
            Vector2 a = Follow("art", ButterArt, P(left, lineY)), b = Follow("art", ButterArt, P(right, lineY)), handle = Follow("art", ButterArt, P(171, lineY));
            GuideLine(ref a, ref b, ref handle);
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

        // A straight drag line from the editor's guide: its first and last points, kept level (these games
        // read only left-to-right progress). The handle keeps its place just in front of the line's start.
        private void GuideLine(ref Vector2 a, ref Vector2 b, ref Vector2 handle)
        {
            if (EditorGuide() is not Vector2[] g) return;
            float span = b.x == a.x ? 0 : (handle.x - a.x) / (b.x - a.x);
            a = g[0];
            b = new Vector2(g[^1].x, a.y);
            handle = new Vector2(a.x + (b.x - a.x) * span, a.y);
        }

        // Drag games along a line: when the progress passes 10%, 30% and 70%, the picture gives a squishy
        // bounce (squash and stretch that settles, anchored at its bottom).
        private static readonly float[] DragMilestones = { .1f, .3f, .7f };
        private int dragMilestone;
        private float dragPulse = -10;

        private void TrackDragProgress(float progress)
        {
            int reached = 0;
            while (reached < DragMilestones.Length && progress >= DragMilestones[reached]) reached++;
            if (reached > dragMilestone) dragPulse = Now;
            dragMilestone = reached; // drops back when the drag restarts
        }

        private void BouncyArt(string id, string art, Rect rect)
        {
            if (BakeHidden(id)) return;
            float t = Now - dragPulse, wobble = Mathf.Exp(-t * 5.5f) * Mathf.Cos(t * 21);
            float w = rect.width * (1 + .07f * wobble), h = rect.height * (1 - .07f * wobble);
            WithOpacity(BakeLayer(id), () => Art(art, new Rect(rect.center.x - w / 2, rect.yMax - h, w, h)));
        }

        // A few soft droplets drifting down from the spray onto the line around point.
        private void DrawMistPuff(Vector2 point)
        {
            for (int i = 0; i < 6; i++)
            {
                float t = (Now * 2.2f + i / 6f) % 1;
                float x = point.x - 18 + i * 7 + Mathf.Sin(i * 2.3f + Now * 4) * 4;
                float y = point.y - 34 + t * 34;
                Circle(new Vector2(x, y), 3 + t * 3, new Color(.6f, .82f, .9f, .55f * (1 - t)));
            }
        }

        private void DrawSweetFilling()
        {
            const float lineY = 396, left = 161, right = 626;
            const int segments = 12;
            BouncyArt("art", "tech_5", P(B("art", FillingArt)));
            Vector2 a = Follow("art", FillingArt, P(left, lineY)), b = Follow("art", FillingArt, P(right, lineY)), handle = Follow("art", FillingArt, P(148, lineY));
            GuideLine(ref a, ref b, ref handle);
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
            TrackDragProgress(filled);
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
            int art = CrispPicture;
            Rect bread = art switch { 1 => new Rect(192, 336, 403, 120), 7 => new Rect(274, 286, 250, 232), _ => new Rect(276, 276, 294, 265) };
            (float left, float right, float lineY, float startX) = art switch { 1 => (185f, 602f, 396f, 176f), 7 => (237f, 560f, 408f, 228f), _ => (240f, 601f, 408f, 239f) };
            // On a picture's own screen its layers show that picture; on the shared one, the round loaf.
            bool own = OnOwnScreen("bake_crisp");
            Rect artStart = own ? bread : CrispArt;
            Vector2 offset = new(-91, -127);
            Rect rest = new(new Vector2(startX, lineY) + offset, new Vector2(190, 121));
            BouncyArt("art", "tech_" + art, P(Follow("art", artStart, bread)));
            Vector2 a = Follow("art", artStart, P(left, lineY)), b = Follow("art", artStart, P(right, lineY));
            if (EditorGuide() is Vector2[] g) { a = g[0]; b = new Vector2(g[^1].x, a.y); }
            // The sprayer sits up-left of where its mist lands; its resting place is its own layer.
            Rect resting = P(Follow("sprayer", own ? rest : SprayerRest, rest));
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
            TrackDragProgress(wet);
            for (float x = a.x; x < Mathf.Lerp(a.x, b.x, wet); x += 14)
                Circle(new Vector2(x, a.y + Mathf.Sin(x * .7f) * 16), 5, new Color(.6f, .82f, .9f, .45f));
            DragLine(a, b, wet, BakeDone, 7);
            if (shapeStart.HasValue)
            {
                // While held, the sprayer rides along the line (its mist lands on the line under the pointer),
                // jiggling as it pumps, with a puff of mist at the nozzle.
                Vector2 mist = new(Mathf.Clamp(pointer.x, a.x - 12, b.x), a.y);
                Vector2 pump = new(0, Mathf.Sin(Now * 26) * 2.5f);
                DrawMistPuff(mist);
                Art("sprayer", new Rect(mist + offset + pump, new Vector2(190, 121)));
            }
            else
            {
                // Resting: a gentle bob so it reads as something to pick up.
                Rect bob = resting;
                bob.y += Mathf.Sin(Now * 2.6f) * 3;
                Art("sprayer", bob);
            }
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
            // The needle and the green zone turn with the dial layer.
            Rect dial = P(B("dial", new Rect(263, 241, 274, 274)));
            Vector2 center = dial.center;
            float dialScale = dial.width / 274;
            // Like kneading: each success spins the needle faster and narrows the green zone,
            // scaled by progress so long recipes end at the same pace as short ones.
            float roundProgress = ovenHits / Mathf.Max(1f, OvenChecks - 1f);
            float speed = (.39f + bakeRecipe * .018f) * Mathf.Lerp(1f, 1.8f, roundProgress);
            float rotation = (Now - stageTime) * speed;
            float phase = Mathf.Repeat(rotation, 1);
            float target = .28f + (ovenHits * 3 + stageMisses + shapes) % 6 * .085f;
            float tolerance = (.083f - bakeRecipe * .0014f) * Mathf.Lerp(1f, .55f, roundProgress);
            BArt("oven", "oven_body", new Rect(176, 262, 452, 253));
            if (!BakeHidden("dial")) Art("dial_face", dial);
            for (float p = target - tolerance; p <= target + tolerance; p += .004f)
                Circle(center + DialPoint(p) * 104 * dialScale, 9 * dialScale, new Color(.62f, .78f, .55f, .95f));
            // The exported needle already leans 19.3 degrees clockwise from twelve o'clock.
            Matrix4x4 original = GUI.matrix;
            Rotate(phase * 360 - 19.3f, center);
            if (!BakeHidden("needle")) Art("dial_needle", dial);
            GUI.matrix = original;
            StageHint("바늘이 초록 구간에 들어오면 Space를 눌러요.", true, true);
            if (rotation >= 1.12f) CheckOven(false);
            else if (TimingButton("오븐 확인 [Space]"))
                CheckOven(Mathf.Abs(phase - target) <= tolerance);
        }

        private static Vector2 DialPoint(float phase)
        {
            float angle = phase * 2 * Mathf.PI;
            return new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
        }

        private void DrawResult()
        {
            string heading = result < 0 ? FailedName(-1 - result, bakeRecipe) : result == bakeRecipe ? "레시피 획득 성공" : Recipes[result].Name + " 완성";
            BText("heading", new Rect(46, 149, 520, 40), bakeHeading, heading);
            ResultFx(P(Follow("art", ResultArt[0], ResultArt[result >= 0 ? result : bakeRecipe])), result >= 0);
            if (result >= 0) { if (!BakeHidden("art")) Art("result_" + result, P(Follow("art", ResultArt[0], ResultArt[result]))); }
            // Failed bakes show the bread being made, burnt (result_N_burnt, made by UI_Editor/tools/make_burnt_breads.py).
            else if (!BakeHidden("art")) Art("result_" + bakeRecipe + "_burnt", P(Follow("art", ResultArt[0], ResultArt[bakeRecipe])));
            string description = practicing
                ? result == bakeRecipe ? $"연습 성공! {Josa(Recipes[bakeRecipe].Name, "을", "를")} 완성했어요."
                    : "연습 결과가 목표 레시피와 달라요. 재료와 기술을 다시 확인해요."
                : result < 0
                ? "퐁! 엉뚱한 빵이 나왔어요. 실패작은 도감에 기록했어요. 의뢰 힌트와 재료를 다시 확인해요."
                : OnMission ? "몰래 굽기에 성공했어요. 들키지 않게 빠져나가요."
                : bakeRecipe == 7 ? "별을 올렸어요! 작업대에서 진열해요."
                : "갓 구운 빵을 의뢰인에게 전해요.";
            BText("hint", new Rect(54, 544, 689, 56), bakeHint, description);
            bool retry = result < 0 || (practicing && result != bakeRecipe);
            // The editor's caption is used when the button does what its screen shows (retry on the failed bake).
            if (BButton("button", new Rect(31, 602, 738, 50), retry ? "다시 만들기" : "탐험으로 돌아가기", retry == result < 0))
            {
                if (retry) { ClearResultModel(); ResetBake(); }
                else CloseOverlay();
            }
        }

        // Explore quest card, drawn from the Figma frame "마을 탐험" (card 362x108 at 24,22).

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

        // The fold lesson is laid out in the UI editor like the baking steps: "시식 행사 · 공통 틀" (fold_frame) holds the
        // notebook, title and the six step tabs, and "시식 행사 1 … 6" (fold_0 … fold_5) hold each step's parts.
        // Parts are drawn in the old Figma panel coordinates (F) scaled onto the notebook page; a layer, when present,
        // places a part in canvas coordinates and FL() carries it back through that scale.
        private const string FoldFrame = "fold_frame";
        private static readonly Rect FoldBoard = F(24, 122, 792, 271);
        private const float FoldScale = .625f;
        private static readonly Vector2 FoldOffset = new(231.5f, 57.3f);
        private string foldScreen;

        // A copy of a text layer that leaves the style's own colour alone (the current tab's highlight).
        private static UiLayout.Layer WithoutColor(UiLayout.Layer layer) => new()
        {
            size = layer.size, font = layer.font, align = layer.align, valign = layer.valign, opacity = layer.opacity, hidden = layer.hidden,
        };

        private UiLayout.Layer FoldLayer(string id) => UiLayout.Find(foldScreen, id);
        private bool FoldHidden(string id) => FoldLayer(id)?.hidden == true;

        // The part's rect in panel coordinates: from its layer, or the panel default.
        private Rect FL(string id, Rect panel)
        {
            if (FoldLayer(id) is not UiLayout.Layer layer) return panel;
            return new Rect((new Vector2(layer.x, layer.y) - FoldOffset) / FoldScale, new Vector2(layer.w, layer.h) / FoldScale);
        }

        // A guide layer's points in panel coordinates, or the defaults.
        private Vector2[] FoldGuide(string id, params Vector2[] panel)
        {
            if (FoldLayer(id) is not { hidden: false } layer || layer.CanvasPoints() is not Vector2[] points) return panel;
            for (int i = 0; i < points.Length; i++) points[i] = (points[i] - FoldOffset) / FoldScale;
            return points;
        }

        private void FoldArt(string id, string art, Rect panel)
        {
            if (!FoldHidden(id)) WithOpacity(FoldLayer(id), () => Art(art, FL(id, panel)));
        }

        private void DrawPuzzle()
        {
            if (bakeTitle == null) SetupBakeStyles();
            foldScreen = "fold_" + puzzleIndex;
            DrawBakeBackdrop();
            Fill(new Rect(0, 0, CanvasWidth, CanvasHeight), new Color(.16f, .1f, .08f, .25f));
            Rect notebook = UiLayout.Rect(FoldFrame, "notebook", RecipeNotebook);
            Art("recipe_notebook", notebook);
            string heading = UiLayout.Find(FoldFrame, "title")?.text is { Length: > 0 } t ? t : "구름카페 시식 행사";
            ScreenLabel(FoldFrame, "title", new Rect(404, 106, 460, 52), heading, bakeTitle);
            // The step tabs: the current one white, the others yellow; their words may be reworded in the editor.
            for (int i = 0; i < FoldSteps.Length; i++)
            {
                bool current = i == puzzleIndex;
                Rect tab = UiLayout.Rect(FoldFrame, "tab_" + i, new Rect(893, 120 + i * 70, 126, 71));
                Art(current ? "recipe_tab_on" : "recipe_tab_off", tab);
                UiLayout.Layer words = UiLayout.Find(FoldFrame, "tab_text_" + i);
                string name = words?.text is { Length: > 0 } w ? w : FoldSteps[i];
                // The editor's words, size and lettering for each tab; the current tab keeps its highlight colour.
                if (words == null) FitText(new Rect(tab.x + 8, tab.y + 3, 104, 64), name, current ? bakeTabActive : bakeTab);
                else if (!words.hidden) LayerLabel(words.Rect, name, current ? bakeTabActive : bakeTab, current ? WithoutColor(words) : words, 1);
            }
            float kx = notebook.width / RecipeNotebook.width, ky = notebook.height / RecipeNotebook.height;
            Rect close = new(notebook.x + (840 - RecipeNotebook.x) * kx, notebook.y + (78 - RecipeNotebook.y) * ky, 48 * kx, 46 * ky);
            if (Clicked(close, close.Contains(pointer)))
            {
                CloseOverlay();
                return;
            }
            ScreenLabel(foldScreen, "hint", new Rect(404, 168, 460, 30), string.IsNullOrEmpty(feedback) ? FoldHints[puzzleIndex] : feedback, foldHint);

            Matrix4x4 screen = GUI.matrix;
            Vector2 canvasPointer = pointer;
            GUI.matrix = screen * Matrix4x4.TRS(FoldOffset, Quaternion.identity, new Vector3(FoldScale, FoldScale, 1));
            pointer = (canvasPointer - FoldOffset) / FoldScale;
            try
            {
                FoldArt("board", "fold_board", FoldBoard);
                switch (puzzleIndex)
                {
                    case 0: DrawButter(); break;
                    case 1: DrawFlap(F(286, 265), F(404, 265)); break;
                    case 2: DrawFlap(F(522, 265), F(406, 265)); break;
                    default: DrawRolling(); break;
                }
            }
            finally
            {
                GUI.matrix = screen;
                pointer = canvasPointer;
            }
            int layers = puzzleIndex < 2 ? 1 : puzzleIndex <= 3 ? 3 : puzzleIndex == 4 ? 9 : 27;
            ScreenLabel(foldScreen, "layers", new Rect(397, 222, 90, 24), $"{layers}겹", foldLayer);

            if (puzzleIndex == 5 && Now - foldDoneAt > 1.2f)
            {
                progress.puzzle = progress.accepted = true;
                Save();
                Show(Current.Hint + "\n\n접기 기술을 익혔어요. 작업대로 가요!");
            }

            void DrawButter()
            {
                // The butter crop is 88x172 with the visible block centred at (44, 84); its grab band is the block.
                Rect resting = FL("butter", F(221, 179, 88, 172));
                Vector2[] box = FoldGuide("target", F(423, 231), F(519, 231), F(519, 293), F(423, 293), F(423, 231));
                Vector2 low = box[0], high = box[0];
                foreach (Vector2 corner in box) { low = Vector2.Min(low, corner); high = Vector2.Max(high, corner); }
                Rect target = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
                Vector2 middle = new(resting.width * .5f, resting.height * 84 / 172);
                FoldArt("dough", "fold_dough", F(309, 179, 280, 172));
                if (!FoldHidden("target"))
                    Dashed(new[] { new Vector2(target.x, target.y), new Vector2(target.xMax, target.y), new Vector2(target.xMax, target.yMax),
                        new Vector2(target.x, target.yMax), new Vector2(target.x, target.y) }, 0, 5, 4, 1.5f, C("#AA8B62"));
                Rect grab = new(resting.x, resting.y + resting.height * 36 / 172, resting.width, resting.height * 96 / 172);
                if (pointerDown && grab.Contains(pointer))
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

            // Drags one edge of the dough to the middle along the editor's fold line (first point → last point).
            void DrawFlap(Vector2 edgeDefault, Vector2 middleDefault)
            {
                Vector2[] line = FoldGuide("fold_line", edgeDefault, middleDefault);
                Vector2 edge = line[0], middle = line[^1];
                bool fromRight = edge.x > middle.x;
                FoldArt("art", "fold_stage_" + puzzleIndex, F(FoldStageArt[puzzleIndex]));
                if (pointerDown && Vector2.Distance(pointer, edge) <= 30)
                {
                    shapeStart = pointer;
                    feedback = "";
                    pointerDown = false;
                }
                float fold = shapeStart.HasValue ? Mathf.Clamp01(Vector2.Dot(pointer - edge, middle - edge) / Mathf.Max((middle - edge).sqrMagnitude, 1)) : 0;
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
                const float strokeLength = 700, low = .35f, high = .69f, burst = .9f;
                if (puzzleIndex == 5)
                {
                    FoldArt("art", "fold_stage_5", F(FoldStageArt[5]));
                    return;
                }
                int stage = Mathf.Min(puzzleIndex, 4);
                Rect sheet = FL("sheet", F(FoldStageArt[stage]));
                // The pin slides along the editor's pin path (its first and last points set the ends).
                Vector2[] path = FoldGuide("pin_path", F(stage == 3 ? 328 : 308, 265), F(stage == 3 ? 483 : 502, 265));
                float left = Mathf.Min(path[0].x, path[^1].x), right = Mathf.Max(path[0].x, path[^1].x);
                float pinWidth = FL("pin", new Rect(0, 0, stage == 3 ? 40 : 38.5f, 0)).width;
                // foldPinX starts outside the track, which would make the pin impossible to grab: centre it first.
                if (foldPinX < left || foldPinX > right) foldPinX = (left + right) * .5f;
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
                if (shapeStart.HasValue)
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
                if (!FoldHidden("sheet")) Art("fold_sheet_" + stage, sheet);
                if (!FoldHidden("pin")) Art("fold_pin_" + stage, new Rect(foldPinX - pinWidth / 2, sheet.y, pinWidth, sheet.height));
                if (puzzleIndex >= 5) return;
                // How far the dough has been rolled, just under the sheet.
                Fill(new Rect(left, sheet.yMax + 8, (right - left) * foldRolled / strokeLength, 6), BakeDone);
                // Gauge: cream track, the green success zone overhanging it, and the knead-bar needle laid flat.
                Rect gauge = FL("gauge", F(749, 187, 24, 147));
                if (FoldHidden("gauge")) return;
                Rect track = new(gauge.x + gauge.width / 24, gauge.y + gauge.height / 147, gauge.width * 22 / 24, gauge.height * 145 / 147);
                Art("fold_gauge", gauge);
                float zoneWidth = track.width * 28 / 22;
                SlicedArt("fold_zone", new Rect(track.center.x - zoneWidth / 2, track.y + track.height * (1 - high), zoneWidth, track.height * (high - low)), 5);
                Vector2 needle = new(track.center.x, track.y + track.height * (1 - Mathf.Clamp01(foldPressure)));
                Matrix4x4 original = GUI.matrix;
                Rotate(90, needle);
                Art("knead_needle", new Rect(needle.x - 4, needle.y - 20, 8, 40));
                GUI.matrix = original;
            }
        }
    }
}
