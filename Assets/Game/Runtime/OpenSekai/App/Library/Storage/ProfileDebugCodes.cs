using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace OpenSekai.App.Library
{
    internal static class ProfileDebugCodes
    {
        internal const string COINS = "rpWHjU62QHLL0e5743kz47x0Fqi5iTmhDu0LW/K/6eY=";
        internal const string ALL_MEDALS = "Ck/dSDJOG1t4AAag6Dh3vuP3Nn8E+hv5p50aIG8BdGo=";

        // In ascending order, starting with the first badge shown in the gallery.
        internal static readonly string[] Ranking = {
            "DJZLHmwD1T24ehdyjyMUHqKHkQdqRAC0vNscnVkveFQ=",
            "ipUAbJUCmmeA/M9IMoL4SXGzaY0TkVqd+s/8oKWRxfY=",
            "T0TFuiYSV/KYM/jNB2YjCZWMK0iRLDB7eGGuQEq1W1Y=",
            "TTyqWQS4I9et+HKQd0wO594WNDRhfIaRbtFVjES35BQ=",
            "i6NmgdvZIpHyy290Yqlrn2a/2UnKpzxlVYwU9PAARFc=",
            "/4G/JA6UtBP7+UBfVjgzmIVC49jlEbuSw9RlUidebGg=",
            "WjsXPJxgoWcivhlJfOCJj4Gy1/oX1Gj+jQLaef3DpG8=",
        };

        // Digest of the complete input mapped to the stable achievement ID.
        internal static readonly IReadOnlyDictionary<string, string> Medals = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["j6QptHmG+Mdj75naOGFL4gGsKQrLzfVQnobjVJzRmRw="] = "HIT-01",
            ["73449/evodQ26fvwUbTBwiDhIsoRu4yO3CObn4bQflM="] = "HIT-02",
            ["fQ31ZBrvw6e6juXANdjvHj7GroBg/QQbcSlo5Rb8xEY="] = "HIT-03",
            ["5edl6/rbbm5Y4GK7F+enCX96AbmyhrIJ84ojHxLlltc="] = "HIT-04",
            ["sgY9v9Z5KNQddagLcVNOtpyqxtDVyMGFQRnJkwrjJJE="] = "SET-03",
            ["ym1/eWsoQUr3hZPS+Vkj0L7LJcKnaWSu7UFemSkKe3A="] = "SET-04",
            ["3tgqlFA0Ba4ecXzjM+Wy+9l7Z5CyF1W7f2yKAMOWtzg="] = "SET-05",
            ["JcbqlBVGUwzkrLLSHpXyq/SnrThMbORuctj6xksRW90="] = "SET-06",
            ["Qb98pOJt3GZR34hjyDAjPoamZtLpjwSBs1coLRR6/4E="] = "MAP-04",
            ["AYlDApH3ggulzgcC9Cm6Gt7lp11GFOVKlqFVRFBJ9FQ="] = "MAP-05",
            ["TtlQt4NyyS0+FV8o2WdzYe8ExSQ/ehkZqiCUTzBXrBo="] = "MAP-06",
            ["Oi0NPmEHxBOJX6vp4gRBoIbIsMlkzULza0qzW6qhFMA="] = "DAY-03",
            ["X1lO4Y8wFvoXlU7JLZjqOGkr3NuvRuENFxkCLwVonMY="] = "DAY-04",
            ["dSRcFh1qp2SRHA82KAMxuqFHKaGdycUl3n8xfq05QTU="] = "DAY-05",
            ["LloLc6eU+5WxvMhZe16IUw6vYqWR/jX6c8lGso6aTpQ="] = "RETRY-03",
            ["3MoJU3MGJ8JEyV7JXmVuPAGaYjGuV4ySGgfIhVJ3uUs="] = "RETRY-04",
            ["A7DUhfLV+K+jSiICtHqmPBeNAYI44iyrHA1l800SRiE="] = "COMBO-04",
            ["xO47WOCJUn6S+dCvkiJ9s77/Vd67CXJtzhxn0M9imr8="] = "COMBO-05",
            ["hov55GmbdmfFk23wSWO2/jemOPBlbK6EtQltBbvNlQA="] = "COMBO-06",
            ["+Xd74BNoL5qZVk/SXwygySCKmnRtLalM5gq0b8Msz2w="] = "FC-02",
            ["D0x4eZVLsct6pwtjJDtusCvT8BkxNC0hOHLJLJ5QOiQ="] = "FC-03",
            ["LB02RZqoW3UAR3J0Raf7warOJYwXBOLvmveievPnT10="] = "FC-04",
            ["lC81uzXVN5vCgxLnbPCrGp1wyH6fgr0tbfl+a5lljnE="] = "FC-05",
            ["VD9lqZyXWSTi5rphhJ/VTFfkon8/eLrEFLasOA4Y/lA="] = "FC-06",
            ["DvplQNW6gnsBgqsjLaMJFmDDHpKRq6LDH+iOLu32jx4="] = "AP-02",
            ["mwvXypvJ4Z4y6W9FNW02UNoyqqifdugMSktEhvjukN8="] = "AP-03",
            ["iWwvd/GLEWZvVU9PBRwbJAkQghn+zV7PXiiqqUUepCY="] = "AP-04",
            ["9KpeK5WWAvHTfdV77x69hdc+pIEG+VwRYWqmCjkenLE="] = "AP-05",
            ["a/0E3dLuJT0rDSetiynE6SSuK0j5gJ0AzUo7OK4YotE="] = "AP-06",
            ["dbZFTmvji2aBvHtgU2DBDZ9O+E8WW1G9QOg4PuqLL/g="] = "EAR-03",
            ["IWA25JEwcgkZQ2Lcley/cnIqMitrGo4tSc7/upaAquA="] = "EAR-04",
            ["LCa/DW433fiIuvVOrMxYQOWzrHXHzyHCnkWPBs2apOU="] = "EAR-05",
            ["C9q/HqjI9tTUKEEp9uAy6Qc9SJs3T3WLScRAxn9tnZo="] = "GREAT-02",
            ["03143W3NVFKKJhZ6QiHd4MJi6uT8mKdKWso31Di3Xhs="] = "GREAT-03",
            ["cESmfIgPGty83f1XBOuwAhRcjexhyFjZFeKa8v5qqAU="] = "GREAT-04",
            ["pmvBmEvCv24B+Ay2jwf6vJo/M8NoSO37MYiYQw6KVFw="] = "GREAT-05",
            ["53YkxsYmjfMgPVqPZ1POes0mfwkHYLYw2WvIztPRMq4="] = "LONG-03",
            ["G2O0ylIMFDLALlXtcr1ofaBZJpyDXJ1q8WGdJDHaq3w="] = "LONG-04",
            ["1Z0B6yOIyP/i3VVLmQ++iiO9pDwAV7v8sGtrV/ZJiBg="] = "LONG-05",
            ["9X5awdLCJZ40f3ex93aaL0JNQQs5V4kGZhfGZd39Ct4="] = "DENSE-02",
            ["I3TujoS/BluKxVIluRRzUqLcm34GhFtlPf6eIGx8BT4="] = "DENSE-03",
            ["KDZQNDUH3GjkCoU3TgOQEqWa+AmOpYDKxlimD80OkoM="] = "DENSE-04",
            ["qWWbjFtv0xUzgeZKzvd0YEW7m2HVdXxBg8qFG53QpGw="] = "DENSE-05",
            ["QOzo5rqXeuvROdmisZb5HJFjRQmdGtNhYBIZiYrEz38="] = "FLICK-03",
            ["w3plygIVutwt9TZFGsm5m7MyEJqRzbEdEEaeRORZobA="] = "FLICK-04",
            ["S7nFsBnpIIV0zosMCIwn2+RjIvzGqYOolv0HQu+lO0M="] = "FLICK-05",
            ["6Idh2NFaN15czUXCIL9qfTWFmldMMYmHFRir/ckCgUw="] = "HOLD-03",
            ["j46AcLyloksL9GU+lnzD2f9TlJeKuGrOdNlJ+2GhdDk="] = "HOLD-04",
            ["IOl5qbJZFpg5RMIdJltbPR8GIopMzjpAoQbDzbLECx4="] = "HOLD-05",
            ["uk9F5Uwy1UuLjWi2lS10S+7osHtwd6J6wOxcGZdRXfI="] = "FCLVL-01",
            ["Sq1hBJvPZkH5/KKT7tCumg4YaHoNoAlu+j307DbFxvc="] = "FCLVL-02",
            ["xR8HS8AdeO+Lc65CO4iWDhLgWm3VZIfNgND4VLmYLnU="] = "FCLVL-03",
            ["alWdunSZacVzDVT9xh9tMKsmZ4cBIxEz9hVhxvsKl+0="] = "FCLVL-04",
            ["nt9II5YnpDRoxoUW8JohguqTBesEINCavnRSVU0flDY="] = "FCLVL-05",
            ["Tjgl0j0IDVzOlXqXVC/n96xNMLWLqy/ZyWRGMAkThvo="] = "FCLVL-06",
            ["JHxpNEpp1+Wk+Fk7lVU+qmaWatDLDhqjABznpAnEv/0="] = "FCLVL-07",
            ["WFi9D5q1KTRVJzAajWgLATSyw4hZSJHx6RyXiwi0vHo="] = "FCLVL-08",
            ["hbCMG8wuAVKxT9S8krgdwQygAQZoreKog40d94wDynA="] = "FCLVL-09",
            ["YgMxdw+nyVxrCtbHELYrd1bXOso9CCyy6dYGf3URC3s="] = "FCLVL-10",
            ["hUr6pRQFadLML8NAQpy3bvmBMULPeHsLbyutIyRXojo="] = "FCLVL-11",
            ["R9+rgjNvAStpsCM/3AoQ+Bdn9tCWK1CnkEGIln9HU+c="] = "FCLVL-12",
            ["BWXZlCD9yZqLzea3JF6r+FQs3XjgrI38oklcm0DHOco="] = "FCLVL-13",
            ["yaNxzXxkUfdrmMjKFCXmpFD+0UOGU1TybTRuCSwNxW4="] = "FCLVL-14",
            ["MIVQGTvJuPjpi+i8v8dHlUxPRIm1FM2Q9DQVwmGvnes="] = "APLVL-01",
            ["I0vvgXUDzV9p6ZyYaR0q3XVdx/vjDospSS7vKzXVQ3c="] = "APLVL-02",
            ["0mti3kGDNzjq8/cEK4Tzzwf9JKZ93wep57msudcjfAs="] = "APLVL-03",
            ["nA5aAku9s2S96C8WG71CBP8SqX5/xjrPaWdVNIXbZ5M="] = "APLVL-04",
            ["hE68Q4cKhydwJdR7yu2+QygfHhgPvDAdW8hajxrESSU="] = "APLVL-05",
            ["rNwH5TqWpzWSZ0tfBwejDHvkuP9Pnwjcxu1Pej0V0vQ="] = "APLVL-06",
            ["2j9C8vOhFlOQR0xTUniFt1kIQS7NoiM7B7l9JaSBt4Y="] = "APLVL-07",
            ["NfQix3FnHQExdnUUZrWVcNOTySi/42qes7t92tXK4KM="] = "APLVL-08",
            ["YAYmHDjlhQTpcSqADVILMJRYJ9GHKIL++ZaxTkTqrM4="] = "APLVL-09",
            ["B23OqpvDxxLdm9nrOdPsfq0igGIqiSvybtWSqN3R0RI="] = "APLVL-10",
            ["Uay4K3XTv5JoyZlGLXfnmJPUIq6aRMH/puRX8Y1t6Rg="] = "APLVL-11",
            ["0FYk1qevatHVxL6f6VLILtD3FP08vS7Y3zrWYJO1CE8="] = "APLVL-12",
            ["w4Ig5VBwSZAFYExet+EzmYJfm/yHjjZvQaHZJjLQ4Ho="] = "APLVL-13",
            ["RpQiIfdO8DKrwjRTva60U3ZiwM3Qg3SxDtcfM9UhrTI="] = "APLVL-14",
            ["VkJTAiFvqYs5VhZaY2eAagRTG1lI/ACQgYX7GBcGsQQ="] = "SETLIST-03",
            ["ESCUKf6bXDe7e1FfrH76hvxOTcCPalpK9Khk8xDJRbk="] = "SETLIST-04",
            ["xr9HQy6Wc37b2KtXbtCoEJwbuSNjiwsOpa6NqBwzHHM="] = "CHAIN-02",
            ["OkXqqW5pDoGnxqvmtD/L5/dIerq8UiJFvcBTgnJZmvg="] = "CHAIN-03",
            ["4XqPYS6NoEr6QWxNDbb/4isxm4MzzR17Uqa9lU/bubI="] = "CHAIN-04",
            ["NCvMU21eUYodba9ppSNdF3jcywIaZGjaMmB1QRQg6po="] = "CHAIN-05",
            ["xVwzd9/irICidcoV39HKWN3mlP9735hxb9LZzVnkcSY="] = "REVIEW-02",
            ["sBK9AW6/3B4+03vSYhZaqI+PzgpSP2+Rbsrodo5o848="] = "REVIEW-03",
            ["hzLyCqrCEzytUTLIVGF32ztozOFAozaZK7p86j1FQNA="] = "REVIEW-04",
            ["P6LCsUTvTa0CZ/6KeAJYZF2ZR3A6lYm1QFzX5oQrR9A="] = "REVIEW-05",
            ["anYe/5/xFLCC4sqpJp4+TbY9aM7DuCJ8ralc8ptBVgo="] = "STAIR-02",
            ["uX6IDRCWdREuYA3wDAqqOwLFBns9HkFNK8wDqR+CF9s="] = "STAIR-03",
            ["OLGAc1gRYoE+5L+hKWEEcupijranJ+C6ni16Co+OAdI="] = "STAIR-04",
            ["iBhm8Aba60gXbfNMBleQE2eChQER2ZIE8MG/wp156ck="] = "STAIR-05",
            ["fMLOhWpiJF3yySa0PlEg1fq9vd9rG8Qz34ZpGEJKkSI="] = "FIX-03",
            ["tr9ZpNQYCz6ssLd+hEEuAa0PPmvAtzCn/RZvaWi63CM="] = "FIX-04",
            ["0MHtKXN9/3F0wMTwQYypfwTZWfiQlbMDTDVVnapg+LM="] = "FIX-05",
            ["09T0jyrtzWTckmvzFyHepZazFT2Ty8A4trCK3AYHBzE="] = "B30-01",
            ["wq7cWKv2PGXv3MWzlmfHD3xK7zSfCMaDf4aachn/VU0="] = "B30-02",
            ["4O87ElWqfZZ03TMXqWnRV3H5Ej0ftkT4C/Z2w46bt/k="] = "B30-03",
            ["PzD3ABkw99dgk+fj40ayKWATyJBxPq2GxpCH9h0WKms="] = "B30-04",
            ["onhq3NonVK/Zm2g/Kn9cXaVHBP4UuYrO762NSHNCw8E="] = "B30-05",
            ["NeHIV0tATxZ6borDW+U1FDFmwzphWSjORLsOQ6vjBg0="] = "B30-06",
            ["DDloCO5MaU4XicA6U8i+t5EyiOWj6SbzhQHd1Ka2Ad0="] = "DANPASS-03",
            ["U8G4BQy1lEhyAyXyYuBW5mO0YO0H4tQzkk3+i0JwDWY="] = "DANPASS-04",
            ["zEj3WnGTL7m+/OKvwI8xjvuwPGos00wNuwKw5AzZ3fs="] = "DANPASS-05",
            ["sBIVHHBiPnY75/gZZurqd/elPCtHmb7ahyqNiU/TOlc="] = "GOLRIOLE-03",
            ["Pnt4OU3K44wlJWV2ct4MWko2sS8HqhiYTAOYXls/OjU="] = "GOLRIOLE-04",
            ["3WBjVzqpiAwsEuvO/kbNMRyQMh16hwnjtH3EJ2InEcQ="] = "GOLRIOLE-05",
            ["aUnlgpGMmhUEytG7RDBITv0+/URiLjfeCBe8kZUj89g="] = "PRISM-01",
            ["TvBMU5DFGgNXzgmfmJUrMmNSZ6UCb1cmKA8BpPbLl9E="] = "ENCORE-01",
            ["I+e7HBGdsxNsN4GJNrhQaLLoIShQxTvnCOUqmg8mhBA="] = "CODA-01",
        };

        internal static string Digest(string input)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(input.Trim().ToUpperInvariant())));
        }
    }
}
