using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace OpenSekai.Infrastructure.Sonolus
{
    /// <summary>One post as a server's post list describes it: an announcement, a news item, a collaboration page.</summary>
    public sealed class SonolusPost
    {
        public string Name { get; private set; }
        public string Title { get; private set; }
        public string Author { get; private set; }
        public DateTimeOffset? Time { get; private set; }
        public IReadOnlyList<SonolusTag> Tags { get; private set; }
        public SonolusSrl Thumbnail { get; private set; }

        public static SonolusPost From(JToken token)
        {
            if (!(token is JObject value))
            {
                return null;
            }

            string name = Json.String(value, "name");
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            return new SonolusPost
            {
                Name = name,
                Title = Json.Text(value, "title") is string title && !string.IsNullOrWhiteSpace(title) ? title : name,
                Author = Json.Text(value, "author") ?? string.Empty,
                Time = SonolusComment.TimeOf(Json.Number(value, "time")),
                Tags = SonolusTag.ListFrom(value["tags"]),
                Thumbnail = SonolusSrl.From(value["thumbnail"])
            };
        }

        internal static List<SonolusPost> ListFrom(JToken token, int limit)
        {
            var posts = new List<SonolusPost>();
            if (!(token is JArray array))
            {
                return posts;
            }

            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (JToken item in array)
            {
                if (posts.Count == limit) break;
                SonolusPost post = From(item);
                if (post != null && names.Add(post.Name))
                {
                    posts.Add(post);
                }
            }

            return posts;
        }
    }

    /// <summary>A post's page: <c>GET /sonolus/posts/{name}</c>. Only the text is shown.</summary>
    public sealed class SonolusPostDetails
    {
        public SonolusPost Post { get; private set; }

        /// <summary>As sent; rendered as Sonolus text where shown.</summary>
        public string Description { get; private set; }

        public static SonolusPostDetails From(JToken token)
        {
            var value = token as JObject;
            SonolusPost post = value != null ? SonolusPost.From(value["item"]) : null;
            return post == null ? null : new SonolusPostDetails { Post = post, Description = Json.String(value, "description") };
        }
    }

    /// <summary>
    /// What a server says about itself, as the announcements page shows it: its own card from <c>/info</c> and the
    /// posts it leads with. A server that sorts posts into sections (Next SEKAI's #ANNOUNCEMENT among players' posts)
    /// gives that section; any other gives the first page of its post list.
    /// </summary>
    public sealed class SonolusAnnouncements
    {
        /// <summary>Posts the page lists at most: one page of a server's list, never a feed to scroll through.</summary>
        internal const int MAX_POSTS = 20;

        /// <summary>Links one text offers at most.</summary>
        internal const int MAX_LINKS = 8;

        internal const string ANNOUNCEMENT_SECTION = "#ANNOUNCEMENT";

        private static readonly Regex _link = new Regex(@"https?://[^\s<>""'`()\[\]{}（）【】「」《》，。、；！？]+",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        public SonolusAnnouncements(SonolusServerInfo info, IReadOnlyList<SonolusPost> posts, string postsError)
        {
            Info = info ?? throw new ArgumentNullException(nameof(info));
            Posts = posts ?? Array.Empty<SonolusPost>();
            PostsError = postsError;
        }

        public SonolusServerInfo Info { get; }
        public IReadOnlyList<SonolusPost> Posts { get; }

        /// <summary>Why the posts could not be read while the server's card could; null when they could, or there are none.</summary>
        public string PostsError { get; }

        /// <summary>
        /// The items of the posts home page's #ANNOUNCEMENT section; null when the page has no such section, so the
        /// caller lists every post instead.
        /// </summary>
        internal static List<SonolusPost> AnnouncementSection(JToken postsInfo)
        {
            if (!(postsInfo is JObject value) || !(value["sections"] is JArray sections))
            {
                return null;
            }

            foreach (JToken item in sections)
            {
                if (item is JObject section
                    && Json.String(section, "title") == ANNOUNCEMENT_SECTION
                    && (Json.String(section, "itemType") ?? "post") == "post")
                {
                    return SonolusPost.ListFrom(section["items"], MAX_POSTS);
                }
            }

            return null;
        }

        /// <summary>
        /// The http and https addresses in <paramref name="text"/>, each once, in order, at most <see cref="MAX_LINKS"/>;
        /// trailing punctuation a sentence puts after an address is left out.
        /// </summary>
        public static IReadOnlyList<string> LinksIn(string text)
        {
            var links = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return links;
            }

            foreach (Match match in _link.Matches(text))
            {
                string link = match.Value.TrimEnd('.', ',', ';', ':', '!', '?', '~', '*', '_');
                if (links.Count == MAX_LINKS) break;
                if (Uri.TryCreate(link, UriKind.Absolute, out Uri uri)
                    && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
                    && !string.IsNullOrEmpty(uri.Host)
                    && string.IsNullOrEmpty(uri.UserInfo)
                    && !links.Contains(link))
                {
                    links.Add(link);
                }
            }

            return links;
        }
    }
}
