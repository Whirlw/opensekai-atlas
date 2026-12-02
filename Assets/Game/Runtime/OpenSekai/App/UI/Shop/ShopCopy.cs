using System;
using System.Collections.Generic;
using OpenSekai.App.Library;
using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>The 商店's words and colors.</summary>
    internal static class ShopCopy
    {
        internal const string TITLE = "商店";
        internal const string SUBTITLE = "通关 Ranked 谱面、解锁成就可获得金币，用来兑换头像、主题和动态背景";
        internal const string WALLET = "我的金币";
        internal const string BALANCE = "金币余额";
        internal const string SPENT = "金币支出";
        internal const string OWNED = "已拥有";
        internal const string HISTORY = "兑换记录";
        internal const string COMING = "即将上架";
        internal const string EXCHANGE = "兑换";
        internal const string SHORT = "金币不足";
        internal const string UNIT = "金币";
        internal const string USE = "使用";
        internal const string IN_USE = "使用中";
        internal const string STOP_USING = "换回默认";

        /// <summary>On a background's picture while the stage plays there.</summary>
        internal const string LIVE_PREVIEW = "实时预览";

        /// <summary>The tabs, in <see cref="ShopCategory"/> order.</summary>
        internal static readonly string[] CategoryNames = { "全部", "头像", "主题", "动态背景" };

        /// <summary>Owned, as on the other pages' 已下载.</summary>
        internal static Color32 OwnedTint => LibraryTheme.Colors.Success;

        internal static string Name(ShopCategory category) => CategoryNames[(int)category];

        /// <summary>Each kind keeps one brand color: its tag, its empty shelf and its glyph in the history.</summary>
        internal static Color32 Tint(ShopCategory category)
        {
            switch (category)
            {
                case ShopCategory.Avatar: return HomeTheme.Colors.Violet;
                case ShopCategory.Theme: return HomeTheme.Colors.Rose;
                case ShopCategory.Background: return HomeTheme.Colors.Periwinkle;
                default: return HomeTheme.Colors.Gold;
            }
        }

        /// <summary>What a kind is for, on its empty shelf.</summary>
        internal static string Pitch(ShopCategory category)
        {
            switch (category)
            {
                case ShopCategory.Avatar: return "新的头像，在首页和个人信息页展示";
                case ShopCategory.Theme: return "换一套界面的配色；有几套连卡片和按钮的形状也一起换";
                case ShopCategory.Background: return "游玩时铺在轨道后面的背景画面";
                default: return "头像、主题和动态背景";
            }
        }

        /// <summary>Where a bought item is used, under its picture in the exchange card.</summary>
        internal static string Usage(ShopCategory category, bool owned)
        {
            if (category == ShopCategory.Avatar)
                return owned ? "在「编辑资料」中选择并保存" : "兑换后可在「编辑资料」中使用";
            return owned ? null : "兑换后可在这里使用";
        }

        /// <summary>The draw a kind's empty shelf and history glyph use until it has goods of its own.</summary>
        internal static Color32[] SamplePalette(ShopCategory category)
        {
            switch (category)
            {
                case ShopCategory.Theme:
                    return new[] { HomeTheme.Colors.Rose, HomeTheme.Colors.Violet, HomeTheme.Colors.Gold };
                case ShopCategory.Background:
                    return new[] { HomeTheme.Colors.Periwinkle, HomeTheme.Colors.Violet, HomeTheme.Colors.Rose };
                default:
                    return new[] { HomeTheme.Colors.Violet };
            }
        }

        /// <summary>The empty tab's line: everything is still to come, or this kind is.</summary>
        internal static string Empty(ShopCategory category) =>
            category == ShopCategory.All ? "商品正在准备中，先攒一些金币吧" : Name(category) + "即将上架";

        /// <summary>The name and a line about each avatar the 商店 sells, by avatar id.</summary>
        private static readonly Dictionary<string, (string Title, string Description)> _avatars =
            new Dictionary<string, (string Title, string Description)>(StringComparer.Ordinal)
            {
                ["note"] = ("音符", "落在判定线上的一枚音符"),
                ["flick"] = ("滑动", "向上划出的音符，带着两道箭头"),
                ["hexagon"] = ("六边形", "大小相套的两层六边形"),
                ["diamond"] = ("菱形", "菱形框里嵌着一颗方钻"),
                ["halo"] = ("光环", "三圈由内向外渐淡的光环"),
                ["orbit"] = ("轨道", "绕着星球运行的一颗小卫星"),
                ["headphones"] = ("耳机", "软垫头梁和两只耳罩，声波从两侧漫出"),
                ["microphone"] = ("麦克风", "聚光灯下的舞台话筒，网罩上一道高光"),
                ["metronome"] = ("节拍器", "摆杆甩到一侧的节拍器，刻度一格一格"),
                ["cassette"] = ("磁带", "贴着标签的盒式磁带，磁带大半绕在一边"),
                ["penlights"] = ("应援棒", "两支交叉的应援棒，光晕连成一片"),
                ["snare_drum"] = ("小军鼓", "鼓面紧绷的小军鼓，两根鼓棒交叉落下"),
                ["star_crown"] = ("星冠", "顶上一颗星的王冠，宝石轮流闪光"),
                ["crystal_note"] = ("水晶音符", "水晶切成的双音符，光沿棱边流过，从另一头散成彩虹"),
                ["galaxy_record"] = ("银河唱片", "旋臂当作音轨的唱片，在唱臂下缓缓转动"),
                ["corona"] = ("日冕", "日食时的日冕，日珥跳动，边缘的钻石环一闪一闪"),
                ["star_whale"] = ("星鲸", "背上缀着星座的鲸，喷出的是星星"),
                ["phoenix_feather"] = ("凤羽", "从深红渐变到金色的凤凰羽毛，余烬向上飘散")
            };

        /// <summary>What the 商店 calls the avatar <paramref name="avatarId"/>, and a line about it; its id when it sells no such avatar.</summary>
        internal static (string Title, string Description) Avatar(string avatarId) =>
            avatarId != null && _avatars.TryGetValue(avatarId, out var copy) ? copy : (avatarId, string.Empty);

        /// <summary>The name of each theme the 商店 sells and a line about it, by theme id.</summary>
        internal static (string Title, string Description) Theme(string themeId)
        {
            switch (themeId)
            {
                case Sekai.UiThemes.SAKURA: return ("樱霞", "梅红的底色配樱粉的强调色，像傍晚的花枝");
                case Sekai.UiThemes.MINT: return ("薄荷", "青绿的底色配薄荷色的强调色，清爽安静");
                case Sekai.UiThemes.AMBER: return ("琥珀", "暖棕的底色配琥珀色的光，像一盏旧台灯");
                case Sekai.UiThemes.ABYSS: return ("深海", "更浓的蓝，强调色是浅水处的青");
                case Sekai.UiThemes.DUSK: return ("暮紫", "入夜前的紫，强调色是淡淡的薰衣草色");
                case Sekai.UiThemes.CRIMSON: return ("绯红", "深红的底色配珊瑚红的强调色");
                case Sekai.UiThemes.GRAPHITE: return ("石墨", "几乎不带颜色的灰，强调色是银白");
                case Sekai.UiThemes.MIDNIGHT: return ("极夜", "接近纯黑的底色配冰蓝的强调色");
                case Sekai.UiThemes.FACET: return ("切面", "连形状一起换：卡片和按钮的角一刀切平，配钢青色");
                case Sekai.UiThemes.BLOCK: return ("方块", "连形状一起换：几乎没有圆角的方块和加粗的描边，灰底配明黄");
                case Sekai.UiThemes.TICKET: return ("票根", "连形状一起换：四个角各咬掉一口，像一张票根，配暖色的纸面");
                case Sekai.UiThemes.LEAF: return ("叶片", "连形状一起换：左上和右下是大圆角，另外两角近乎直角，配草木绿");
                default: return (themeId, string.Empty);
            }
        }

        // The stages' colors beside the brand's: the ALL PERFECT prism of 棱镜回廊.
        private static readonly Color32 _prismPink = new Color32(255, 146, 214, 255);
        private static readonly Color32 _prismViolet = new Color32(186, 158, 255, 255);
        private static readonly Color32 _prismCyan = new Color32(112, 224, 255, 255);

        /// <summary>The name of each stage the 商店 sells, a line about it and the colors its picture is drawn in, by stage id.</summary>
        internal static (string Title, string Description, Color32[] Palette) Background(string stageId)
        {
            // A stage is drawn in its own colors whatever theme is on, so its picture takes the default ones.
            OpenSekai.Shared.UI.UiPalette brand = OpenSekai.Shared.UI.UiPalette.Default;
            Color32 periwinkle = brand.Periwinkle, violet = brand.Violet, rose = brand.Rose;
            switch (stageId)
            {
                case Sekai.LiveStages.DEEP_SPACE:
                    return ("深空巡航", "星点从轨道尽头流向四周，远处一颗带环的行星，卫星绕着它慢慢转", new[] { periwinkle, violet, violet });
                case Sekai.LiveStages.AURORA_PLAIN:
                    return ("极光平原", "轨道两侧的网格向你滚来，极光在远处缓缓飘动", new[] { periwinkle, violet, rose });
                case Sekai.LiveStages.ORBIT_TUNNEL:
                    return ("星轨隧道", "一圈圈带着卫星的轨道环从尽头迎面而来，掠过屏幕边缘", new[] { periwinkle, violet, periwinkle });
                case Sekai.LiveStages.PRISM_CORRIDOR:
                    return ("棱镜回廊", "方框与菱形框交替的走廊，每一框都带着 ALL PERFECT 的棱镜色", new[] { _prismViolet, _prismPink, _prismCyan });
                default:
                    return (stageId, string.Empty, new[] { periwinkle });
            }
        }

        internal static string NowUsing(ShopItem item) => "正在使用「" + item.Title + "」";

        internal const string BACK_TO_DEFAULT = "已换回默认背景";

        internal const string THEME_BACK_TO_DEFAULT = "已换回默认主题";

        internal const string STAGE_NOT_SAVED = "设置没有保存，请稍后再试";

        /// <summary>The purchase is saved, but the wallet could not be read back to show it.</summary>
        internal const string BOUGHT_NOT_SHOWN = "兑换已保存，金币暂时读不出来，请稍后重新进入商店";

        /// <summary>Under the avatar picker, for an avatar still on sale.</summary>
        internal static string AvatarOnSale(int price) => "需在商店用 " + ProfileCopy.Number(price) + " " + UNIT + "兑换";

        /// <summary>One purchase per item: the same id on a retry, and the store says it is already there.</summary>
        internal static string TransactionId(ShopItem item) => "shop:" + item.Id;

        /// <summary>A count of coins, with the minus sign of the style guide when it is below zero.</summary>
        internal static string Coins(long value) => value < 0 ? "−" + ProfileCopy.Number(-value) : ProfileCopy.Number(value);

        internal static string Spent(int amount) => "−" + ProfileCopy.Number(amount) + " " + UNIT;

        internal static string Price(int price) => ProfileCopy.Number(price);

        internal static string Short(long missing) => "还差 " + ProfileCopy.Number(missing) + " " + UNIT;

        internal const string HISTORY_EMPTY = "还没有兑换记录。\n通关 Ranked 谱面、解锁成就可获得金币";

        internal static string Bought(ShopItem item) => "已兑换「" + item.Title + "」";

        internal static string BoughtWhen(DateTimeOffset when) => "兑换于 " + HomeScreen.DescribeWhen(when);

        /// <summary>The count beside the tabs.</summary>
        internal static string OwnedCount(int owned, int total) => OWNED + " " + owned + " / " + total;

        internal static string LoadError(Exception exception) =>
            exception is System.IO.InvalidDataException ? "金币记录无法识别，请检查运行日志" : "金币记录读取失败，请稍后重试";

        /// <param name="insufficient">The balance turned out to be too low after all (spent elsewhere meanwhile).</param>
        internal static string BuyError(Exception exception, bool insufficient) =>
            insufficient ? SHORT : exception is InvalidOperationException ? "现在还不能兑换，请稍后再试" : "兑换没有保存，请稍后再试";
    }
}
