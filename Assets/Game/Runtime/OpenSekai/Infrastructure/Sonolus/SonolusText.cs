using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace OpenSekai.Infrastructure.Sonolus
{
    /// <summary>
    /// Renders Sonolus text for display. Servers write labels as text constants the client
    /// localizes, following https://wiki.sonolus.com/custom-server-specs/misc/text-localization:
    /// <list type="bullet">
    /// <item><c>#KEY</c> is the key's text; <c>#KEY:argument</c> puts the argument in the text's
    /// <c>{0}</c>, or appends it when there is none. The argument is itself text, so keys nest
    /// (<c>#AUTHOR:#SEPARATOR_COLON:Kai</c> reads 作者：Kai).</item>
    /// <item><c>##:literal</c> escapes; <c>##LOCALIZE:{json}</c> picks a language;
    /// <c>##TIME_RELATIVE:ms</c> and <c>##TIME_FULL:ms</c> format a Unix time.</item>
    /// <item>Multi-line text is read one line at a time.</item>
    /// </list>
    /// Known publishers also have translations for their own display text. Query keys and values
    /// must always come from the original response.
    /// </summary>
    public static class SonolusText
    {
        private const int MAX_DEPTH = 32;
        private const string PLACEHOLDER_SUFFIX = "_PLACEHOLDER";

        // Simplified Chinese first, then Traditional, then English, then the first one given.
        private static readonly string[] _languages = { "zhs", "zh-Hans", "zh-CN", "zh", "zht", "zh-Hant", "en" };

        private static readonly Regex _untitledChartsAgo = new Regex(@"^(\d+)(mo|yr|y|w|d|h|m|s) ago$", RegexOptions.CultureInvariant);

        // Standard Sonolus constants (the Text list of @sonolus/core). "{0}" marks where an
        // argument goes; without it the argument follows the text.
        private static readonly Dictionary<string, string> _table = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Separators and wrappers
            ["#PREFIX_LIST"] = "· ",
            ["#PREFIX_QUOTE"] = "> ",
            ["#SEPARATOR_SPACE"] = " ",
            ["#SEPARATOR_COMMA"] = "，",
            ["#SEPARATOR_COLON"] = "：",
            ["#SEPARATOR_AND"] = " & ",
            ["#SEPARATOR_PLUS"] = " + ",
            ["#SEPARATOR_SLASH"] = " / ",
            ["#SEPARATOR_LESSER"] = " < ",
            ["#SEPARATOR_GREATER"] = " > ",
            ["#SEPARATOR_QUOTE_SINGLE_LEFT"] = "‘",
            ["#SEPARATOR_QUOTE_SINGLE_RIGHT"] = "’",
            ["#SEPARATOR_QUOTE_DOUBLE_LEFT"] = "“",
            ["#SEPARATOR_QUOTE_DOUBLE_RIGHT"] = "”",
            ["#SEPARATOR_PARENTHESIS_LEFT"] = "（",
            ["#SEPARATOR_PARENTHESIS_RIGHT"] = "）",
            ["#SEPARATOR_BRACKET_LEFT"] = "[",
            ["#SEPARATOR_BRACKET_RIGHT"] = "]",
            ["#SURROUND_QUOTES_SINGLE"] = "‘{0}’",
            ["#SURROUND_QUOTES_DOUBLE"] = "“{0}”",
            ["#SURROUND_PARENTHESES"] = "（{0}）",
            ["#SURROUND_BRACKETS"] = "[{0}]",

            // Item kinds
            ["#CUSTOM_SERVER"] = "自定义服务器",
            ["#COLLECTION"] = "收藏",
            ["#SERVER"] = "服务器",
            ["#POST"] = "帖子",
            ["#PLAYLIST"] = "歌单",
            ["#LEVEL"] = "谱面",
            ["#LEVELS"] = "谱面",
            ["#SKIN"] = "皮肤",
            ["#BACKGROUND"] = "背景",
            ["#EFFECT"] = "音效",
            ["#PARTICLE"] = "粒子",
            ["#ENGINE"] = "引擎",
            ["#REPLAY"] = "回放",
            ["#USER"] = "用户",
            ["#ROOM"] = "房间",

            // Results
            ["#GRADE"] = "评级",
            ["#ARCADE_SCORE"] = "街机分数",
            ["#ACCURACY_SCORE"] = "准确度分数",
            ["#COMBO"] = "连击",
            ["#PERFECT"] = "PERFECT",
            ["#GREAT"] = "GREAT",
            ["#GOOD"] = "GOOD",
            ["#MISS"] = "MISS",
            ["#JUDGMENT"] = "判定",
            ["#ACCURACY"] = "准确度",
            ["#SCORE"] = "分数",
            ["#RANKING"] = "排名",

            // Fields, search and sorting
            ["#FILTER"] = "筛选",
            ["#SORT"] = "排序",
            ["#SORT_BY"] = "排序方式",
            ["#SORT_ORDER"] = "排序顺序",
            ["#ORDER"] = "顺序",
            ["#KEYWORDS"] = "关键词",
            ["#KEYWORD"] = "关键词",
            ["#NAME"] = "名称",
            ["#SOURCE"] = "来源",
            ["#RATING"] = "等级",
            ["#RATING_MINIMUM"] = "最低等级",
            ["#RATING_MAXIMUM"] = "最高等级",
            ["#MIN_RATING"] = "最低等级",
            ["#MAX_RATING"] = "最高等级",
            ["#TITLE"] = "标题",
            ["#SUBTITLE"] = "副标题",
            ["#ARTISTS"] = "艺术家",
            ["#TIME"] = "时间",
            ["#DATE"] = "日期",
            ["#AUTHOR"] = "作者",
            ["#AUTHORS"] = "作者",
            ["#COAUTHOR"] = "共同作者",
            ["#COLLABORATOR"] = "合作者",
            ["#LYRICIST"] = "作词",
            ["#COMPOSER"] = "作曲",
            ["#ARRANGER"] = "编曲",
            ["#DESCRIPTION"] = "描述",
            ["#GENRE"] = "曲风",
            ["#TYPE"] = "类型",
            ["#CATEGORY"] = "分类",
            ["#STATUS"] = "状态",
            ["#LANGUAGE"] = "语言",
            ["#DIFFICULTY"] = "难度",
            ["#VERSION"] = "版本",
            ["#LENGTH"] = "时长",
            ["#LENGTH_MINIMUM"] = "最短时长",
            ["#LENGTH_MAXIMUM"] = "最长时长",
            ["#ADDITIONAL_INFORMATION"] = "附加信息",
            ["#TIMEZONE"] = "时区",
            ["#REGION"] = "地区",
            ["#TAG"] = "标签",
            ["#TAGS"] = "标签",
            ["#INCLUDE_TAG"] = "包含标签",
            ["#EXCLUDE_TAG"] = "排除标签",
            ["#CONTENT"] = "内容",
            ["#COMMENT"] = "评论",
            ["#COMMENTS"] = "评论",
            ["#MESSAGE"] = "消息",
            ["#NOTIFICATION"] = "通知",
            ["#ROLE"] = "身份",
            ["#PERMISSION"] = "权限",
            ["#SEARCH"] = "搜索",
            ["#ADVANCED"] = "高级",
            ["#QUICK"] = "快速",
            ["#PUBLISHED_AT"] = "发布时间",
            ["#CREATED_AT"] = "上传时间",
            ["#UPDATED_AT"] = "更新时间",
            ["#PLAYS"] = "游玩次数",
            ["#DOWNLOADS"] = "下载次数",
            ["#LIKES"] = "点赞",

            // Common values
            ["#ON"] = "开",
            ["#OFF"] = "关",
            ["#YES"] = "是",
            ["#NO"] = "否",
            ["#NONE"] = "无",
            ["#ANY"] = "任意",
            ["#ALL"] = "全部",
            ["#OTHERS"] = "其他",
            ["#SHORT"] = "短",
            ["#LONG"] = "长",
            ["#HIGH"] = "高",
            ["#MID"] = "中",
            ["#LOW"] = "低",
            ["#ASCENDING"] = "升序",
            ["#DESCENDING"] = "降序",
            ["#DEFAULT"] = "默认",
            ["#RANDOM"] = "随机",

            // Difficulties stay in the game's own capitals
            ["#SIMPLE"] = "SIMPLE",
            ["#EASY"] = "EASY",
            ["#NORMAL"] = "NORMAL",
            ["#HARD"] = "HARD",
            ["#EXPERT"] = "EXPERT",
            ["#MASTER"] = "MASTER",
            ["#APPEND"] = "APPEND",
            ["#PRO"] = "PRO",
            ["#TECHNICAL"] = "TECHNICAL",
            ["#SPECIAL"] = "SPECIAL",

            // Units and times
            ["#PERCENTAGE_UNIT"] = "{0}%",
            ["#YEAR_UNIT"] = "{0} 年",
            ["#MONTH_UNIT"] = "{0} 个月",
            ["#DAY_UNIT"] = "{0} 天",
            ["#HOUR_UNIT"] = "{0} 小时",
            ["#MINUTE_UNIT"] = "{0} 分钟",
            ["#SECOND_UNIT"] = "{0} 秒",
            ["#MILLISECOND_UNIT"] = "{0} 毫秒",
            ["#YEAR_PAST"] = "{0} 年前",
            ["#MONTH_PAST"] = "{0} 个月前",
            ["#WEEK_PAST"] = "{0} 周前",
            ["#DAY_PAST"] = "{0} 天前",
            ["#HOUR_PAST"] = "{0} 小时前",
            ["#MINUTE_PAST"] = "{0} 分钟前",
            ["#SECOND_PAST"] = "{0} 秒前",
            ["#MILLISECOND_PAST"] = "{0} 毫秒前",
            ["#YEAR_FUTURE"] = "{0} 年后",
            ["#MONTH_FUTURE"] = "{0} 个月后",
            ["#DAY_FUTURE"] = "{0} 天后",
            ["#HOUR_FUTURE"] = "{0} 小时后",
            ["#MINUTE_FUTURE"] = "{0} 分钟后",
            ["#SECOND_FUTURE"] = "{0} 秒后",
            ["#MILLISECOND_FUTURE"] = "{0} 毫秒后",

            // Sections
            ["#NEWEST"] = "最新",
            ["#OLDEST"] = "最早",
            ["#RECOMMENDED"] = "推荐",
            ["#POPULAR"] = "热门",
            ["#FEATURED"] = "精选",
            ["#TRENDING"] = "趋势",
            ["#HOT"] = "热门",
            ["#NEW"] = "新",
            ["#STAFF_PICK"] = "精选",
            ["#COMPETITIVE"] = "竞技",
            ["#TOURNAMENT"] = "比赛",
            ["#HOLIDAY"] = "节日",
            ["#LIMITED"] = "限定",
            ["#ANNOUNCEMENT"] = "公告",
            ["#INFORMATION"] = "信息",
            ["#HELP"] = "帮助",
            ["#MAINTENANCE"] = "维护",
            ["#EVENT"] = "活动",
            ["#UPDATE"] = "更新",
            ["#RELATED"] = "相关",
            ["#SAME_AUTHOR"] = "同一作者",
            ["#SAME_ARTISTS"] = "同一艺术家",
            ["#SAME_RATING"] = "同等级",
            ["#SAME_CATEGORY"] = "同分类",
            ["#SAME_DIFFICULTY"] = "同难度",
            ["#SAME_GENRE"] = "同曲风",
            ["#SAME_VERSION"] = "同版本",
            ["#OTHER_AUTHORS"] = "其他作者",
            ["#OTHER_ARTISTS"] = "其他艺术家",
            ["#OTHER_RATINGS"] = "其他等级",
            ["#OTHER_CATEGORIES"] = "其他分类",
            ["#OTHER_DIFFICULTIES"] = "其他难度",
            ["#OTHER_GENRES"] = "其他曲风",
            ["#OTHER_VERSIONS"] = "其他版本",

            // Visibility and level tags
            ["#DRAFT"] = "草稿",
            ["#PUBLIC"] = "公开",
            ["#PRIVATE"] = "私有",
            ["#UNLISTED"] = "未列出",
            ["#FAVORITE"] = "收藏",
            ["#POP"] = "流行",
            ["#ROCK"] = "摇滚",
            ["#HIPHOP"] = "嘻哈",
            ["#COUNTRY"] = "乡村",
            ["#ELECTRONIC"] = "电子",
            ["#METAL"] = "金属",
            ["#CLASSICAL"] = "古典",
            ["#FOLK"] = "民谣",
            ["#INDIE"] = "独立",
            ["#ANIME"] = "动画",
            ["#VOCALOID"] = "VOCALOID",
            ["#REMIX"] = "混音",
            ["#INSTRUMENTAL"] = "纯音乐",
            ["#SHORT_VERSION"] = "短版",
            ["#LONG_VERSION"] = "长版",
            ["#CUT_VERSION"] = "剪辑版",
            ["#FULL_VERSION"] = "完整版",
            ["#EXTENDED_VERSION"] = "加长版",
            ["#LIVE_VERSION"] = "现场版",
            ["#MEDLEY"] = "串烧",
            ["#EXPLICIT"] = "露骨内容",
            ["#MULTI_FINGER"] = "多指",
            ["#FULL_HAND"] = "全手",
            ["#CROSS_HAND"] = "交叉手",
            ["#GIMMICK"] = "特殊机制",
            ["#EPILEPSY"] = "光敏警告",
            ["#COLLABORATION"] = "合作",

            // People
            ["#OWNER"] = "所有者",
            ["#ADMIN"] = "管理员",
            ["#DEVELOPER"] = "开发者",
            ["#MODERATOR"] = "版主",
            ["#REVIEWER"] = "审核员",
            ["#BANNED"] = "已封禁",
            ["#PLAYER"] = "玩家",
            ["#WINNER"] = "获胜者",

            // Actions and states
            ["#ADD"] = "添加",
            ["#ADDED"] = "已添加",
            ["#CREATE"] = "创建",
            ["#CREATED"] = "已创建",
            ["#REPLY"] = "回复",
            ["#REPLIED"] = "已回复",
            ["#REVIEW"] = "审核",
            ["#REVIEWING"] = "审核中",
            ["#REVIEWED"] = "已审核",
            ["#VERIFY"] = "验证",
            ["#VERIFYING"] = "验证中",
            ["#VERIFIED"] = "已验证",
            ["#UPLOAD"] = "上传",
            ["#UPLOADING"] = "上传中",
            ["#UPLOADED"] = "已上传",
            ["#SUBMIT"] = "提交",
            ["#SUBMITTING"] = "提交中",
            ["#SUBMITTED"] = "已提交",
            ["#EDIT"] = "编辑",
            ["#EDITING"] = "编辑中",
            ["#EDITED"] = "已编辑",
            ["#LIKE"] = "点赞",
            ["#LIKED"] = "已点赞",
            ["#DISLIKE"] = "点踩",
            ["#DISLIKED"] = "已点踩",
            ["#BOOKMARK"] = "收藏",
            ["#BOOKMARKED"] = "已收藏",
            ["#DELETE"] = "删除",
            ["#DELETED"] = "已删除",
            ["#REMOVED"] = "已移除",
            ["#RESTORED"] = "已恢复",
            ["#LOCK"] = "锁定",
            ["#LOCKED"] = "已锁定",
            ["#UNLOCKED"] = "已解锁",
            ["#PIN"] = "置顶",
            ["#PINNED"] = "置顶",
            ["#UNPINNED"] = "已取消置顶",
            ["#FOLLOWING"] = "关注中",
            ["#FOLLOWED"] = "已关注",
            ["#SUBSCRIBED"] = "已订阅",
            ["#PUBLISH"] = "发布",
            ["#PUBLISHING"] = "发布中",
            ["#PUBLISHED"] = "已发布",
            ["#APPROVED"] = "已通过",
            ["#DENIED"] = "已拒绝",
            ["#ACCEPTED"] = "已接受",
            ["#REJECTED"] = "已驳回",
            ["#STARRED"] = "已标星"
        };

        private static readonly Dictionary<string, string> _untitledCharts = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Advanced Search"] = "高级搜索",
            ["Enter text"] = "输入文字",
            ["Random Rated Chart"] = "随机评定谱面",
            ["Rated Charts"] = "评定谱面",
            ["Which charts to show by staff rating. Starts from what you set in Configuration."] = "按团队评定筛选要显示的谱面，初始值取自你在服务器配置中的设置。",
            ["Unrated"] = "未评定",
            ["Staff Pick"] = "精选",
            ["Spotlight"] = "聚光推荐",
            ["Don't Filter by Staff Pick"] = "不限",
            ["Only Staff Picks"] = "仅精选谱面",
            ["Only Not Staff Picks"] = "仅非精选谱面",
            ["Minimum Rating"] = "最低等级",
            ["Maximum Rating"] = "最高等级",
            ["Title Contains"] = "标题包含",
            ["Chart Author Name Contains"] = "谱面作者名称包含",
            ["Charter Name Contains"] = "谱师名称包含",
            ["Description Contains"] = "简介包含",
            ["Artists Contains"] = "艺术家名称包含",
            ["Minimum Likes"] = "最少点赞数",
            ["Maximum Likes"] = "最多点赞数",
            ["Minimum Comments"] = "最少评论数",
            ["Maximum Comments"] = "最多评论数",
            ["Tags (comma-separated)"] = "标签（用英文逗号分隔）",
            ["Enter tags"] = "输入标签",
            ["Must include tags"] = "必须包含的标签",
            ["Must not include tags"] = "必须排除的标签",
            ["Multi-Finger Recommended"] = "建议多指",
            ["3 Fingers"] = "3 指",
            ["4 Fingers"] = "4 指",
            ["5 Fingers"] = "5 指",
            ["6+ Fingers"] = "6 指以上",
            ["Showcase Chart"] = "展示谱",
            ["Stamina Chart"] = "耐力谱",
            ["Long Chart"] = "长谱",
            ["Short Chart"] = "短谱",
            ["Dynamic Stages"] = "动态舞台",
            ["Sort By"] = "排序方式",
            ["Sort by options.\nNote: Title is sorted from A-Z when descending."] = "排序依据。\n注意：选择降序时，标题按 A–Z 排列。",
            ["Date Published"] = "发布时间",
            ["Date Uploaded"] = "上传时间",
            ["Rating"] = "等级",
            ["Likes"] = "点赞数",
            ["Comments Count"] = "评论数",
            ["Trending"] = "热度",
            ["Title (A-Z)"] = "标题（A–Z）",
            ["Sort Order"] = "排序顺序",
            ["Descending"] = "降序",
            ["Ascending"] = "升序",
            ["Random Staff Pick"] = "随机精选",
            ["Staff picks are charts we've reviewed and found both fun and playable!"] = "精选谱面由团队审核，兼顾趣味性和可玩性。",
            ["Arcade Score"] = "街机分数",
            ["Accuracy Score"] = "准确度分数",
            ["Arcade Score (no speed bonus)"] = "街机分数（无速度加成）",
            ["Ranked Match"] = "排位赛",
            ["Least Combo Breaks"] = "最少断连",
            ["Least Misses"] = "最少 MISS",
            ["Perfect Count"] = "PERFECT 数"
        };

        private static readonly Dictionary<string, string> _sbuga = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["#ADVANCED"] = "高级搜索",
            ["#ARTISTS"] = "演唱者",
            ["#CATEGORY"] = "演唱版本",
            ["Descending"] = "降序",
            ["Ascending"] = "升序",
            ["Ascending or Descending"] = "升序或降序",
            ["25時、ナイトコードで。"] = "25时，在 Nightcord。",
            ["ALL ORIGINAL ユニット"] = "全原创组合",
            ["ALLユニット"] = "全组合",
            ["バーチャル・シンガー"] = "虚拟歌手",
            ["Nightcord at 25:00 ver."] = "25时，在 Nightcord。版",
            ["COLORFUL LIVE ver."] = "COLORFUL LIVE 版",
            ["Instrumental ver."] = "纯伴奏版",
            ["Leo/need ver."] = "Leo/need 版",
            ["MORE MORE JUMP！ ver."] = "MORE MORE JUMP！版",
            ["VIRTUAL SINGER ver."] = "虚拟歌手版",
            ["Vivid BAD SQUAD ver."] = "Vivid BAD SQUAD 版",
            ["COLORFUL STAGE! The Movie ver."] = "《世界计划》剧场版",
            ["Ensemble Stars!! Crossover ver."] = "《偶像梦幻祭！！》联动版",
            ["Cover ver."] = "其他演唱版",
            ["April Fool's ver."] = "愚人节版",
            ["コネクトライブ(DAY1)ver."] = "Connect Live 第 1 天版",
            ["コネクトライブ(DAY1/DAY2)ver."] = "Connect Live 第 1、2 天版",
            ["Connect Live (DAY1 Night) ver."] = "Connect Live 第 1 天晚场版",
            ["Connect Live (DAY1 Day) ver."] = "Connect Live 第 1 天日场版",
            ["コネクトライブ(DAY2)ver."] = "Connect Live 第 2 天版",
            ["Connect Live (DAY2 Night) ver."] = "Connect Live 第 2 天晚场版",
            ["Connect Live (DAY2 Day) ver."] = "Connect Live 第 2 天日场版",
            ["Connect Live ver."] = "Connect Live 版",
            ["SEKAI ver."] = "SEKAI 版",
            ["Wonderlands×Showtime ver."] = "Wonderlands×Showtime 版"
        };

        private static readonly Dictionary<string, string> _nextSekai = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["#ADVANCED"] = "高级搜索",
            ["6+ Input"] = "6 指以上",
            ["Dynamic Stages"] = "动态舞台",
            ["CotW"] = "本周谱面"
        };

        /// <summary>Renders Sonolus text, with the translations of this publisher's own display text.</summary>
        public static string Localize(string text, SonolusServerAddress server = null) => Localize(text, server, DateTimeOffset.UtcNow);

        /// <summary><see cref="Localize(string, SonolusServerAddress)"/> with relative times measured from <paramref name="now"/>.</summary>
        internal static string Localize(string text, SonolusServerAddress server, DateTimeOffset now)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            Dictionary<string, string> publisher = PublisherTable(server);
            if (publisher != null && publisher.TryGetValue(text, out string whole))
            {
                return whole;
            }

            if (text.IndexOf('\n') < 0)
            {
                return Evaluate(text, publisher, now, 0);
            }

            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = Evaluate(lines[i].TrimEnd('\r'), publisher, now, 0);
            }

            return string.Join("\n", lines);
        }

        private static Dictionary<string, string> PublisherTable(SonolusServerAddress server)
        {
            switch (server?.Host)
            {
                case "untitledcharts.com":
                case "untitledcharts.com:443":
                    return _untitledCharts;
                case "sonolus.sbuga.com":
                case "sonolus.sbuga.com:443":
                    return _sbuga;
                case "coconut.sonolus.com":
                case "coconut.sonolus.com:443":
                    return server.Prefix == "/next-sekai" ? _nextSekai : null;
                default:
                    return null;
            }
        }

        private static string Evaluate(string text, Dictionary<string, string> publisher, DateTimeOffset now, int depth)
        {
            if (publisher != null && publisher.TryGetValue(text, out string translated))
            {
                return translated;
            }

            if (ReferenceEquals(publisher, _untitledCharts) && TryUntitledChartsAgo(text, out string ago))
            {
                return ago;
            }

            if (text.Length < 2 || text[0] != '#' || depth > MAX_DEPTH)
            {
                return text;
            }

            int colon = text.IndexOf(':');
            string head = colon < 0 ? text : text.Substring(0, colon);
            string argument = colon < 0 ? null : text.Substring(colon + 1);
            if (head[1] == '#')
            {
                return Function(head, argument, now) ?? text;
            }

            if (!IsKey(head))
            {
                return text;
            }

            string template = Template(head, publisher);
            string value = argument == null ? string.Empty : Evaluate(argument, publisher, now, depth + 1);
            return template.Contains("{0}") ? template.Replace("{0}", value) : template + value;
        }

        // A key is # then capitals, digits and underscores, starting with a letter, so "#1" stays as written.
        private static bool IsKey(string head)
        {
            if (head.Length < 2 || head[1] < 'A' || head[1] > 'Z')
            {
                return false;
            }

            for (int i = 2; i < head.Length; i++)
            {
                char c = head[i];
                if (!(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '_')
                {
                    return false;
                }
            }

            return true;
        }

        private static string Template(string key, Dictionary<string, string> publisher)
        {
            if (publisher != null && publisher.TryGetValue(key, out string own))
            {
                return own;
            }

            if (_table.TryGetValue(key, out string text))
            {
                return text;
            }

            if (key.EndsWith(PLACEHOLDER_SUFFIX, StringComparison.Ordinal)
                && _table.TryGetValue(key.Substring(0, key.Length - PLACEHOLDER_SUFFIX.Length), out string field))
            {
                return "输入" + field;
            }

            string words = key.Substring(1).Replace('_', ' ').ToLowerInvariant();
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(words);
        }

        // ##-functions; null leaves the text as written.
        private static string Function(string head, string argument, DateTimeOffset now)
        {
            switch (head)
            {
                case "##":
                    return argument;
                case "##LOCALIZE":
                    return argument == null ? null : PickLanguage(argument) ?? argument;
                case "##TIME_RELATIVE":
                    return TryTime(argument, out long relative) ? Relative(relative, now) : argument;
                case "##TIME_FULL":
                    return TryTime(argument, out long full)
                        ? DateTimeOffset.FromUnixTimeMilliseconds(full).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                        : argument;
                default:
                    return argument;
            }
        }

        private static string PickLanguage(string json)
        {
            JObject texts;
            try
            {
                texts = JObject.Parse(json);
            }
            catch (Newtonsoft.Json.JsonException)
            {
                return null;
            }

            foreach (string language in _languages)
            {
                if (texts[language] is JValue value && value.Type == JTokenType.String)
                {
                    return (string)value;
                }
            }

            foreach (JProperty property in texts.Properties())
            {
                if (property.Value.Type == JTokenType.String)
                {
                    return (string)property.Value;
                }
            }

            return null;
        }

        private static bool TryTime(string argument, out long milliseconds)
        {
            milliseconds = 0L;
            if (argument == null
                || !double.TryParse(argument.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                || double.IsNaN(value) || Math.Abs(value) > 253402300799000d)
            {
                return false;
            }

            milliseconds = (long)value;
            return true;
        }

        private static string Relative(long milliseconds, DateTimeOffset now)
        {
            long difference = milliseconds - now.ToUnixTimeMilliseconds();
            bool future = difference > 0L;
            long span = Math.Abs(difference);
            const long SECOND = 1000L;
            const long MINUTE = 60L * SECOND;
            const long HOUR = 60L * MINUTE;
            const long DAY = 24L * HOUR;
            if (span < SECOND)
            {
                return future ? "即将" : "刚刚";
            }

            (string unit, long size) = span >= 365L * DAY ? ("YEAR", 365L * DAY)
                : span >= 30L * DAY ? ("MONTH", 30L * DAY)
                : span >= DAY ? ("DAY", DAY)
                : span >= HOUR ? ("HOUR", HOUR)
                : span >= MINUTE ? ("MINUTE", MINUTE)
                : ("SECOND", SECOND);
            string template = _table["#" + unit + (future ? "_FUTURE" : "_PAST")];
            return template.Replace("{0}", (span / size).ToString(CultureInfo.InvariantCulture));
        }

        // UntitledCharts formats its own times ("2m ago", "11h ago") instead of sending ##TIME_RELATIVE.
        private static bool TryUntitledChartsAgo(string text, out string translated)
        {
            translated = null;
            Match match = _untitledChartsAgo.Match(text);
            if (!match.Success)
            {
                return false;
            }

            string key = match.Groups[2].Value switch
            {
                "s" => "#SECOND_PAST",
                "m" => "#MINUTE_PAST",
                "h" => "#HOUR_PAST",
                "d" => "#DAY_PAST",
                "w" => "#WEEK_PAST",
                "mo" => "#MONTH_PAST",
                _ => "#YEAR_PAST"
            };
            translated = _table[key].Replace("{0}", match.Groups[1].Value);
            return true;
        }
    }
}
