using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using static HsMod.PluginConfig;
using static HsMod.Utils;

namespace HsMod
{
    // /heroskins 页面：查看各职业英雄皮肤，勾选 Mix 模式的精选皮肤并写回 HsMixHeroSkins.json
    public static class WebHeroSkins
    {
        public static readonly TAG_CLASS[] ClassOrder =
        {
            TAG_CLASS.DEATHKNIGHT, TAG_CLASS.DEMONHUNTER, TAG_CLASS.DRUID, TAG_CLASS.HUNTER, TAG_CLASS.MAGE, TAG_CLASS.PALADIN,
            TAG_CLASS.PRIEST, TAG_CLASS.ROGUE, TAG_CLASS.SHAMAN, TAG_CLASS.WARLOCK, TAG_CLASS.WARRIOR
        };

        // 保存只接受带自定义头的请求（触发 CORS 预检，这里不回 CORS 头），Origin 必须和 Host 一致，
        // Host 必须是 IP 或 localhost（挡 DNS rebinding）。局域网里其他电脑也能用。
        public static bool IsTrustedSaveRequest(HttpListenerRequest request)
        {
            if (request.Headers["X-HsMod-HeroSkins"] != "save") return false;
            string host = request.Url.Host;
            if (host != "localhost" && !IPAddress.TryParse(host.Trim('[', ']'), out _)) return false;
            string origin = request.Headers["Origin"];
            return string.IsNullOrEmpty(origin) || origin == $"http://{request.Url.Authority}";
        }

        private static string EnglishName(int dbId, string fallback)
        {
            try
            {
                string en = GameDbf.Card.GetRecord(dbId)?.Name?.GetString(Locale.enUS);
                return string.IsNullOrEmpty(en) ? fallback : en;
            }
            catch { return fallback; }
        }

        public class SkinRow
        {
            public int id { get; set; }
            public string card { get; set; }
            public string name { get; set; }
            public string en { get; set; }
            public string tier { get; set; }
            public bool pick { get; set; }
            public bool excluded { get; set; }
        }

        public class SkinsResponse
        {
            public string mode { get; set; }
            public string file { get; set; }
            public bool ready { get; set; }
            public Dictionary<string, List<SkinRow>> classes { get; set; }
        }

        public static string GetHeroSkinsJson()
        {
            var skins = RandomPremiumHeroSkin.GetCollectibleHeroSkins();
            // 游戏自带的 Newtonsoft.Json 是裁剪版，JObject/JArray 加载不了（VTable setup failed），只能序列化普通对象
            var classes = new Dictionary<string, List<SkinRow>>();
            foreach (TAG_CLASS heroClass in ClassOrder)
            {
                RandomPremiumHeroSkin.ParseMixEntries(heroClass, out List<int> picks, out HashSet<int> excluded);
                var rows = new List<SkinRow>();
                foreach (var def in skins.Where(x => x.GetClass() == heroClass))
                {
                    string cardId = def.GetCardId();
                    int dbId = GameUtils.TranslateCardIdToDbId(cardId);
                    string name = def.GetName();
                    var tier = RandomPremiumHeroSkin.GetTier(def);
                    rows.Add(new SkinRow
                    {
                        id = dbId,
                        card = cardId,
                        name = name,
                        en = EnglishName(dbId, name),
                        tier = tier == RandomPremiumHeroSkin.SkinTier.Mythic ? "mythic" : tier == RandomPremiumHeroSkin.SkinTier.Diamond ? "diamond" : "other",
                        pick = picks.Contains(dbId) && tier == RandomPremiumHeroSkin.SkinTier.Other,
                        excluded = excluded.Contains(dbId) && tier != RandomPremiumHeroSkin.SkinTier.Other
                    });
                }
                classes[heroClass.ToString()] = rows.OrderByDescending(x => x.id).ToList();
            }
            var root = new SkinsResponse
            {
                mode = randomPremiumHeroSkin.Value.ToString(),
                file = RandomPremiumHeroSkin.MixFilePath,
                ready = skins.Count > 0,
                classes = classes
            };
            return JsonConvert.SerializeObject(root);
        }

        private const string FileHeader = @"// 随机高级皮肤“混搭（Mix）”模式额外加入的精选皮肤，由 HsMod 网页 /heroskins 生成，也可以手改（改完重启游戏）。
// 键是职业：DEATHKNIGHT DEMONHUNTER DRUID HUNTER MAGE PALADIN PRIEST ROGUE SHAMAN WARLOCK WARRIOR
// 值是皮肤列表，每项可以写 dbId（数字）或 cardId（字符串，如 ""HERO_04bf""）。
// 同职业的钻石和神话皮肤已经内置，不用写在这里；不想要的内置皮肤在前面加 - 排除，如 -133263。
// 排除在“全部”模式下也生效。
";

        // body: { "PALADIN": [dbId, ...], ... }，是全部职业的完整列表；正数是精选，负数是排除的内置皮肤
        public static bool SaveMixPicks(string body, out string output)
        {
            Dictionary<string, List<int>> request;
            try { request = JsonConvert.DeserializeObject<Dictionary<string, List<int>>>(body); }
            catch (Exception ex) { output = "bad json: " + ex.Message; return false; }
            if (request == null) { output = "empty"; return false; }

            var skins = RandomPremiumHeroSkin.GetCollectibleHeroSkins();
            if (skins.Count == 0) { output = "card data not loaded yet"; return false; }
            var byId = new Dictionary<int, EntityDef>();
            foreach (var def in skins) byId[GameUtils.TranslateCardIdToDbId(def.GetCardId())] = def;

            var sb = new StringBuilder(FileHeader);
            sb.Append("{\n");
            var blocks = new List<string>();
            int total = 0, totalExcluded = 0;
            foreach (TAG_CLASS heroClass in ClassOrder)
            {
                var key = request.Keys.FirstOrDefault(k => string.Equals(k, heroClass.ToString(), StringComparison.OrdinalIgnoreCase));
                if (key == null) continue;
                // 精选必须是这个职业的普通皮肤，排除必须是这个职业的内置钻石/神话皮肤
                bool Valid(int id) => byId.TryGetValue(Math.Abs(id), out var def) && def.GetClass() == heroClass
                    && (RandomPremiumHeroSkin.GetTier(def) == RandomPremiumHeroSkin.SkinTier.Other) == (id > 0);
                var all = (request[key] ?? new List<int>()).Distinct().Where(Valid).ToList();
                var ids = all.Where(id => id > 0).Concat(all.Where(id => id < 0)).ToList();
                total += all.Count(id => id > 0);
                totalExcluded += all.Count(id => id < 0);
                if (ids.Count == 0) continue;
                var block = new StringBuilder($"  \"{heroClass}\": [\n");
                for (int i = 0; i < ids.Count; i++)
                {
                    var def = byId[Math.Abs(ids[i])];
                    string name = def.GetName();
                    string en = EnglishName(Math.Abs(ids[i]), name);
                    string label = (ids[i] < 0 ? "排除 " : "") + (en == name ? name : $"{en} / {name}");
                    string num = ids[i] + (i < ids.Count - 1 ? "," : "");
                    block.Append($"    {num.PadRight(8)}// {def.GetCardId()} {label.Replace("\n", " ")}\n");
                }
                block.Append("  ]");
                blocks.Add(block.ToString());
            }
            sb.Append(string.Join(",\n", blocks));
            sb.Append("\n}\n");

            try
            {
                string path = RandomPremiumHeroSkin.MixFilePath;
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch (Exception ex) { output = "write failed: " + ex.Message; return false; }

            RandomPremiumHeroSkin.LoadMixSkins();
            MyLogger(BepInEx.Logging.LogLevel.Info, $"RandomPremiumHeroSkin: saved {total} mix skins, {totalExcluded} excluded, from /heroskins");
            output = "{\"saved\":" + total + ",\"excluded\":" + totalExcluded + "}";
            return true;
        }
    }
}
