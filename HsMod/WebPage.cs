using Assets;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using static HsMod.PluginConfig;

namespace HsMod
{
    public class WebPage
    {
        public const string Viewport = "<meta name=\"viewport\" content=\"width=device-width, user-scalable=no, initial-scale=1.0, maximum-scale=1.0, minimum-scale=1.0\">";
        private static string GenerateBtn()
        {
            string btn = @" <a href=""/info""><button class=""btn_li"">主要信息</button><br/></a><br />";
            btn += @"<a href=""/pack""><button class=""btn_li"">卡包信息</button><br/></a><br />";
            btn += @"<a href=""/collection""><button class=""btn_li"">卡牌收藏</button><br /></a><br />";
            btn += @"<a href=""/disenchant""><button class=""btn_li"">卡牌分解</button><br /></a><br />";
            btn += @"<a href=""/skins""><button class=""btn_li"">皮肤信息</button><br /></a><br />";
            btn += @"<a href=""/heroskins""><button class=""btn_li"">英雄皮肤轮换</button><br /></a><br />";
            btn += @"<a href=""/lettuce""><button class=""btn_li"">佣兵关卡</button><br /></a><br />";
            btn += @"<a href=""/mercenaries""><button class=""btn_li"">佣兵收藏</button><br /></a><br />";
            if (System.IO.File.Exists(CommandConfig.hsMatchLogPath)) btn += @"<a href=""/matchlog""><button class=""btn_li"">炉石对局</button><br /></a><br />";
            string configUrl = File.Exists(Path.Combine(PluginConfig.HsModWebSite, "config", "index.html")) ? "/config/index.html" : "/config";
            btn += $@"<a href=""{configUrl}""><button class=""btn_li"">{LocalizationManager.GetLangValue("config.page.button")}</button><br /></a><br />";
            btn += @"<a href=""/about""><button class=""btn_li"">关&emsp;&emsp;于</button><br /></a><br />";
            return btn;
        }

        private static string GenerateNav(string title)
        {
            string nav = string.Empty;
            if (title != "index")
            {
                nav = "<center><ul class=\"nav_ui\">";
                var btns = GenerateBtn().Replace("<br/>", "").Split("<br />");
                foreach (string btn in btns)
                {
                    nav += $@"<li class=""nav_li"">{btn}</li>";
                }
                nav += "</ul></center><br />";
            }

            return nav;
        }

        public static StringBuilder Template(string title = "", string body = "", bool useViewport = true)
        {
            StringBuilder builder = new StringBuilder();

            string templateContent = FileManager.ReadEmbeddedFile("./WebResources/HsMod.template.html");
            string nav = GenerateNav(title);

            templateContent = templateContent
                .Replace("{PluginInfo.PLUGIN_GUID}", PluginInfo.PLUGIN_GUID)
                .Replace("{useViewport}", useViewport ? Viewport : "")
                .Replace("{title}", title)
                .Replace("{nav}", nav)
                .Replace("{body}", body)
                .Replace("{webPageBackImg}", webPageBackImg.Value);
            builder.Append(templateContent);

            return builder;
        }

        public static StringBuilder Template(StringBuilder body, string title = "", bool useViewport = true)
        {
            StringBuilder builder = new StringBuilder();

            string templateContent = FileManager.ReadEmbeddedFile("./WebResources/HsMod.template.html");

            string nav = GenerateNav(title);

            templateContent = templateContent
                .Replace("{PluginInfo.PLUGIN_GUID}", PluginInfo.PLUGIN_GUID)
                .Replace("{useViewport}", useViewport ? Viewport : "")
                .Replace("{title}", title)
                .Replace("{nav}", nav)
                .Replace("{body}", body.ToString())
                .Replace("{webPageBackImg}", webPageBackImg.Value);
            builder.Append(templateContent);
            return builder;
        }

        public static StringBuilder HomePage()
        {
            var btn = GenerateBtn();
            string body = @"<h1 style=""text-align: center; opacity: 0.6;"">HsMod</h1>";
            body += $@"<div style=""text-align: center; width: auto; position: absolute; top: 50%; left: 50%; transform: translate(-50%,-50%);"">{btn}</div>";
            return Template("index", body);
        }


        public static StringBuilder AboutPage()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine(@"<h3 style=""text-align: center;"">关于HsMod</h3>");
            builder.AppendLine($"<p>Author: <a href='https://github.com/Pik-4'>Pik_4</a><br />Page Last Updated: 2024.11.05<br />HsMod Version:{PluginInfo.PLUGIN_VERSION}</p><br />");
            builder.AppendLine(FileManager.ReadEmbeddedFile($"./WebResources/about.{pluginInitLanague.Value}.html"));
            return Template(builder, "About");
        }

        public static StringBuilder ShellPage()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine(@"<h3 style=""text-align: center;"">WebShell</h3>");
            builder.AppendLine(FileManager.ReadEmbeddedFile("./WebResources/shell.html"));
            return Template(builder, "WebShell");
        }

        public static StringBuilder InfoPage()
        {
            StringBuilder builder = new StringBuilder();

            builder.Append(@"<h3 style=""text-align: center;"">进程信息</h3>");
            builder.Append("PID: ");
            builder.Append(System.Diagnostics.Process.GetCurrentProcess()?.Id.ToString());
            builder.Append($" ({System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture})");
            builder.Append("<br />");
            builder.Append("<hr />");
            builder.Append(@"<h3 style=""text-align: center;"">基本信息</h3>");
            NetCache netCache = NetCache.Get();
            try
            {
                builder.Append("账号：");
                builder.Append(BnetPresenceMgr.Get()?.GetMyPlayer()?.GetBattleTag()?.ToString());
                builder.Append("<br />");
                CurrencyManager currencyManager;
                if (Blizzard.T5.Services.ServiceManager.TryGet<CurrencyManager>(out currencyManager))
                {
                    currencyManager?.RefreshWallet();
                    builder.Append("金币：");
                    builder.Append(currencyManager?.GetBalance(CurrencyType.GOLD).ToString());
                    builder.Append("<br />");
                }
                builder.Append("奥数之尘：");
                builder.Append(netCache?.GetArcaneDustBalance().ToString());
                builder.Append("<br />");
                builder.Append("竞技场门票：");
                builder.Append(netCache?.GetArenaTicketBalance().ToString());
                builder.Append("<br />");
            }
            catch (Exception ex)
            {
                builder.Append($@"基本信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p><br />");
            }
            finally
            {
                builder.Append("<hr />");
            }
            builder.Append(@"<h3 style=""text-align: center;"">战令信息</h3>");
            try
            {
                Hearthstone.DataModels.RewardTrackDataModel trackDataModel = Hearthstone.Progression.RewardTrackManager.Get().GetRewardTrack(Global.RewardTrackType.GLOBAL).TrackDataModel;
                builder.Append($"炉石：{trackDataModel.Level}&emsp;&emsp;");
                builder.Append("进度：" + ((trackDataModel.Level == trackDataModel.LevelHardCap && trackDataModel.Xp == 0) ? "已满级！" : trackDataModel.XpProgress) + "<br />");
                trackDataModel = Hearthstone.Progression.RewardTrackManager.Get().GetRewardTrack(Global.RewardTrackType.BATTLEGROUNDS).TrackDataModel;
                builder.Append($"酒馆：{trackDataModel.Level}&emsp;&emsp;");
                builder.Append("进度：" + ((trackDataModel.Level == trackDataModel.LevelHardCap && trackDataModel.Xp == 0) ? "已满级！" : trackDataModel.XpProgress) + "<br />");
            }
            catch (Exception ex)
            {
                builder.Append($@"战令信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p><br />");
            }
            finally
            {
                builder.Append("<hr />");
            }
            builder.Append(@"<h3 style=""text-align: center;"">天梯信息</h3>");
            try
            {
                MedalInfoTranslator localPlayerMedalInfo = RankMgr.Get().GetLocalPlayerMedalInfo();
                TranslatedMedalInfo currentMedal = null;
                string rankMode = "";
                for (int i = 1; i <= 4; i++)
                {
                    switch (i)
                    {
                        case 1:
                            currentMedal = localPlayerMedalInfo.GetCurrentMedal(PegasusShared.FormatType.FT_CLASSIC);
                            rankMode = "经典";
                            break;
                        case 2:
                            currentMedal = localPlayerMedalInfo.GetCurrentMedal(PegasusShared.FormatType.FT_STANDARD);
                            rankMode = "标准";
                            break;
                        case 3:
                            currentMedal = localPlayerMedalInfo.GetCurrentMedal(PegasusShared.FormatType.FT_WILD);
                            rankMode = "狂野";
                            break;
                        case 4:
                            currentMedal = localPlayerMedalInfo.GetCurrentMedal(PegasusShared.FormatType.FT_TWIST);
                            rankMode = "幻变";
                            break;
                    }
                    string rankName = Utils.RankIdxToString(currentMedal.starLevel);
                    string detail = (rankName == "传说") ? currentMedal.legendIndex.ToString() + " 名" : currentMedal.earnedStars.ToString() + " 星";
                    builder.Append($@"{rankMode}：{rankName}&emsp;{detail}&emsp;&emsp;");
                    builder.Append($@"赛季场次：{currentMedal.seasonWins}胜 - {currentMedal.seasonGames}场");
                    builder.Append($@"（{string.Format("{0:P1}", (float)currentMedal.seasonWins / (float)currentMedal.seasonGames)}）<br />");
                }
                NetCache.NetCacheMercenariesPlayerInfo mercenariesPlayerInfo = NetCache.Get()?.GetNetObject<NetCache.NetCacheMercenariesPlayerInfo>();
                builder.Append($@"佣兵：{mercenariesPlayerInfo.PvpRating}（当前）- {mercenariesPlayerInfo.PvpSeasonHighestRating}（最高）&emsp;&emsp;");
                builder.Append($@"宝箱进度：{mercenariesPlayerInfo.PvpRewardChestWinsProgress}/{mercenariesPlayerInfo.PvpRewardChestWinsRequired} <br />");
            }
            catch (Exception ex)
            {
                builder.Append($@"天梯信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p><br />");

            }
            finally
            {
                builder.Append("<hr />");
            }
            builder.Append(@"<h3 style=""text-align: center;"">任务信息</h3>");
            try
            {
                Hearthstone.DataModels.QuestListDataModel dailyQuestListDataModel = new Hearthstone.DataModels.QuestListDataModel();
                Hearthstone.DataModels.QuestListDataModel weeklyQuestListDataModel = new Hearthstone.DataModels.QuestListDataModel();
                Hearthstone.DataModels.QuestListDataModel specialQuestListDataModel = new Hearthstone.DataModels.QuestListDataModel();
                Hearthstone.DataModels.QuestListDataModel battlegroundsQuestListDataModel = new Hearthstone.DataModels.QuestListDataModel();

                foreach (Hearthstone.DataModels.QuestDataModel item in Hearthstone.Progression.QuestManager.Get().CreateActiveQuestsDataModel(Assets.QuestPool.QuestPoolType.DAILY, QuestPool.RewardTrackType.GLOBAL, true).Quests)
                {
                    if (item == null || dailyQuestListDataModel.Quests.Count > 4)
                    {
                        break;
                    }
                    dailyQuestListDataModel.Quests.Add(item);
                }
                builder.Append(@"<h4>日常任务</h4>");
                foreach (Hearthstone.DataModels.QuestDataModel item in dailyQuestListDataModel.Quests)
                {
                    if (item != null)
                    {
                        if (item?.QuestId > 0)
                        {
                            builder.Append("<li>");
                            builder.Append($@"{item?.Status} {item?.Name}：{item?.Description}<br />进度：{item?.ProgressMessage}<br />");
                            builder.Append($@"经验奖励：{item?.RewardTrackXp}");
                            builder.Append((item?.RerollCount > 0) ? "（可刷新）" : "");
                            builder.Append("</li><br />");
                        }
                        else
                        {
                            builder.Append("<li>");
                            builder.Append($@"{item?.TimeUntilNextQuest}");
                            builder.Append("</li>");
                            break;
                        }
                    }
                }

                foreach (Hearthstone.DataModels.QuestDataModel item in Hearthstone.Progression.QuestManager.Get().CreateActiveQuestsDataModel(Assets.QuestPool.QuestPoolType.WEEKLY, QuestPool.RewardTrackType.GLOBAL, true).Quests)
                {
                    if (item == null || weeklyQuestListDataModel.Quests.Count > 4)
                    {
                        break;
                    }
                    weeklyQuestListDataModel.Quests.Add(item);
                }
                builder.Append(@"<h4>每周任务</h4>");
                foreach (Hearthstone.DataModels.QuestDataModel item in weeklyQuestListDataModel.Quests)
                {
                    if (item != null)
                    {
                        if (item?.QuestId > 0)
                        {
                            builder.Append("<li>");
                            builder.Append($@"{item?.Status} {item?.Name}：{item?.Description}<br />进度：{item?.ProgressMessage}<br />");
                            builder.Append($@"经验奖励：{item?.RewardTrackXp}");
                            builder.Append((item?.RerollCount > 0) ? "（可刷新）" : "");
                            builder.Append("</li><br />");
                        }
                        else
                        {
                            builder.Append("<li>");
                            builder.Append($@"{item?.TimeUntilNextQuest}");
                            builder.Append("</li>");
                            break;
                        }
                    }
                }

                foreach (var questsType in (QuestPool.RewardTrackType[])Enum.GetValues(typeof(QuestPool.RewardTrackType)))
                {
                    foreach (Hearthstone.DataModels.QuestDataModel item in Hearthstone.Progression.QuestManager.Get().CreateActiveQuestsDataModel(Assets.QuestPool.QuestPoolType.NONE, questsType, true)?.Quests)
                    {
                        if (item == null)
                        {
                            continue;
                        }
                        specialQuestListDataModel.Quests.Add(item);
                    }
                    foreach (Hearthstone.DataModels.QuestDataModel item in Hearthstone.Progression.QuestManager.Get().CreateActiveQuestsDataModel(Assets.QuestPool.QuestPoolType.EVENT, questsType, true)?.Quests)
                    {
                        if (item == null)
                        {
                            continue;
                        }
                        specialQuestListDataModel.Quests.Add(item);
                    }
                }

                if (specialQuestListDataModel.Quests.Count >= 1 && specialQuestListDataModel.Quests[0].QuestId > 0)
                {
                    builder.Append(@"<h4>活动任务</h4>");
                    foreach (Hearthstone.DataModels.QuestDataModel item in specialQuestListDataModel.Quests.ToList().Where((x, i) => specialQuestListDataModel.Quests.ToList().FindIndex(z => z.QuestId == x.QuestId) == i).ToList())
                    {
                        if (item != null)
                        {
                            if (item?.QuestId > 0)
                            {
                                builder.Append("<li>");
                                builder.Append($@"{item.PoolType} {item?.Status} {item?.Name}：{item?.Description}<br />");
                                builder.Append($@"奖励：{item?.Rewards?.Description}<br />");
                                builder.Append($@"经验：{item?.RewardTrackXp}<br />进度：{item?.ProgressMessage}<br />");
                                if (item.NextInChain != 0)
                                {
                                    int nextQuestID = item.NextInChain;
                                    builder.Append("任务链：<br />");
                                    while (nextQuestID != 0)
                                    {
                                        var nextQuest = GameDbf.Quest.GetRecord(nextQuestID);
                                        if (nextQuest == null) break;
                                        builder.Append("<li>");
                                        builder.Append($@"{nextQuestID} {nextQuest?.Name?.GetString()}：{nextQuest?.Description?.GetString()}<br />");
                                        builder.Append("</li>");
                                        nextQuestID = nextQuest.NextInChain;
                                    }
                                }
                                builder.Append($@"距离活动结束还剩：" + (!String.IsNullOrEmpty(item.TimeUntilExpiration) ? item.TimeUntilExpiration.ToString() : "未知"));
                                builder.Append(" ");
                                builder.Append(item.Abandonable ? "（可放弃）" : "");
                                builder.Append((item?.RerollCount > 0) ? "(可刷新）" : "");
                                builder.Append("</li><br />");
                            }
                            else
                            {
                                break;
                            }
                        }
                    }
                }

                foreach (Hearthstone.DataModels.QuestDataModel item in Hearthstone.Progression.QuestManager.Get().CreateActiveQuestsDataModel(Assets.QuestPool.QuestPoolType.WEEKLY, QuestPool.RewardTrackType.BATTLEGROUNDS, true).Quests)
                {
                    if (item == null)
                    {
                        break;
                    }
                    battlegroundsQuestListDataModel.Quests.Add(item);
                }
                builder.Append(@"<h4>每周酒馆</h4>");
                foreach (Hearthstone.DataModels.QuestDataModel item in battlegroundsQuestListDataModel.Quests)
                {
                    if (item != null)
                    {
                        if (item?.QuestId > 0)
                        {
                            builder.Append("<li>");
                            builder.Append($@"{item?.Status} {item?.Name}：{item?.Description}<br />进度：{item?.ProgressMessage}<br />");
                            builder.Append($@"经验奖励：{item?.RewardTrackXp}");
                            builder.Append((item?.RerollCount > 0) ? "（可刷新）" : "");
                            builder.Append("</li><br />");
                        }
                        else
                        {
                            builder.Append("<li>");
                            builder.Append($@"{item?.TimeUntilNextQuest}");
                            builder.Append("</li>");
                            break;
                        }
                    }
                }
                builder.Append(@"<h4>佣兵任务</h4>");
                foreach (PegasusLettuce.MercenariesVisitorState mercenariesVisitorState in NetCache.Get().GetNetObject<NetCache.NetCacheMercenariesVillageVisitorInfo>().VisitorStates
                                                                                           .OrderByDescending(x => LettuceVillageDataUtil.CreateTaskModelFromTaskState(x.ActiveTaskState, null).TaskType)
                                                                                           .ThenBy(x => LettuceVillageDataUtil.CreateTaskModelFromTaskState(x.ActiveTaskState, null).MercenaryId)
                                                                                           .ToList())
                {
                    Hearthstone.DataModels.MercenaryVillageTaskItemDataModel mercenaryVillageTaskItemDataModel = LettuceVillageDataUtil.CreateTaskModelFromTaskState(mercenariesVisitorState.ActiveTaskState, null);
                    builder.Append("<li>");
                    builder.Append($"[{mercenaryVillageTaskItemDataModel.TaskType}] [{mercenaryVillageTaskItemDataModel.MercenaryName}]&emsp;");
                    if (mercenaryVillageTaskItemDataModel.TaskType == Assets.MercenaryVisitor.VillageVisitorType.STANDARD)
                    {
                        builder.Append($@"任务{mercenaryVillageTaskItemDataModel.TaskChainIndex + 1} - ");
                    }
                    builder.Append($"{mercenaryVillageTaskItemDataModel.Title}<br />{mercenaryVillageTaskItemDataModel.Description}<br />");
                    builder.Append($"任务奖励：{mercenaryVillageTaskItemDataModel.RewardList.Description}<br />");
                    builder.Append($"任务进度：{mercenaryVillageTaskItemDataModel.ProgressMessage}");
                    if (mercenaryVillageTaskItemDataModel.IsTimedEvent)
                        builder.Append($"<br />剩余时间：{mercenaryVillageTaskItemDataModel.RemainingEventTime}<br />");
                    builder.Append("</li><br />");
                }


            }
            catch (Exception ex)
            {
                builder.Append($@"任务信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p><br />");
            }
            finally
            {
                builder.Append("<hr />");
            }

            return Template(builder, "Info");
        }

        public static StringBuilder CollectionPage()
        {
            string body = "";
            body += @"<h3 style=""text-align: center;"">可分解卡牌信息</h3>";
            Utils.CardCount cards = new Utils.CardCount();
            List<Utils.CollectionCard> collectionCards = new List<Utils.CollectionCard>();
            try
            {
                if (SceneMgr.Get().GetMode() != SceneMgr.Mode.COLLECTIONMANAGER)
                {
                    throw new Exception();
                }
                string temp = @"<table border=0 style=""text-align: center;""><tr><th>卡牌名称</th><th>卡牌质量</th><th>卡牌数量</th></tr>";
                foreach (var record in CollectionManager.Get()?.GetOwnedCards())
                {
                    if (record != null
                        && record.IsCraftable
                        && (!record.IsHeroSkin)
                        && (!record.IsMercenaryAbility)
                        && (record.Set != TAG_CARD_SET.CORE)
                        && (record.OwnedCount > 0))
                    {
                        collectionCards.Add(new Utils.CollectionCard { Name = record.Name, Rarity = record.Rarity, Premium = record.PremiumType, Count = record.OwnedCount });
                    }

                }
                foreach (var card in collectionCards.Distinct().ToList())
                {
                    temp += "<tr>";
                    temp += $"<td>{card.Name}</td>";
                    temp += $@"{Utils.CardsCount(card.Rarity, card.Premium, card.Count, ref cards)}";
                    temp += "</tr>";
                }
                temp += "</table>";

                body += $"<li>全部卡牌数量：{cards.total}，其中金卡数量：{cards.gTotal}</li>";
                body += $"<li>普通卡牌数量：{cards.common + cards.gCommon}，其中金卡数量：{cards.gCommon}</li>";
                body += $"<li>稀有卡牌数量：{cards.rare + cards.gRare}，其中金卡数量：{cards.gRare}</li>";
                body += $"<li>史诗卡牌数量：{cards.epic + cards.gEpic}，其中金卡数量：{cards.gEpic}</li>";
                body += $"<li>传说卡牌数量：{cards.legendary + cards.gLegendary}，其中金卡数量：{cards.gLegendary}</li>";
                body += $"<li>能分解的奥术之尘：{cards.totalDust}</li>";
                body += "<br /><hr />";
                //body += temp;
            }
            catch (Exception ex)
            {
                body += $@"卡牌信息获取异常，请重新进入收藏模式。<br /><p style=""white-space: pre-line;"">{ex}</p><br />";
            }
            finally
            {
                //body += "<hr />";
            }
            return Template("Collection", body);
        }

        // 列出可以分解的卡（多余张数，或用得很少的卡），同一张卡的各个版本合成一行；分解只在勾选、点按钮并确认后由 Utils.Disenchanter 执行
        public static StringBuilder DisenchantPage()
        {
            string body = @"<h3 style=""text-align: center;"">卡牌分解</h3>";
            int setFilterAt = body.Length;   // 扩展包筛选要等算出清单后才知道有哪些扩展包，最后插到标题下面
            try
            {
                var settings = Utils.DisenchantSettings.Get();
                bool extraScope = settings.scope != Utils.DisenchantSettings.ScopeAll;
                // 页面自己的设置：最少对局数、范围、优先保留。保存走带校验的 POST，保存后刷新页面
                string keepOptions = string.Join("", new[] { TAG_PREMIUM.GOLDEN, TAG_PREMIUM.NORMAL, TAG_PREMIUM.SIGNATURE, TAG_PREMIUM.DIAMOND }
                    .Select(p => $@"<option value=""{p}""{(settings.keepFirst == p.ToString() ? " selected" : "")}>{Utils.UsedCards.PremiumName(p)}</option>"));
                body += $@"<p>最少对局数 <input type=""number"" id=""hsMinGames"" min=""0"" value=""{settings.minGames}"" style=""width: 7em;"" />
范围 <select id=""hsScope"" onchange=""document.getElementById('hsKeepWrap').style.display = this.value === 'all' ? 'none' : ''"">
<option value=""{Utils.DisenchantSettings.ScopeExtra}""{(extraScope ? " selected" : "")}>多余张数（传说保留 1 张，其他保留 2 张；只看不到最少对局数的卡，填 0 不筛选）</option>
<option value=""{Utils.DisenchantSettings.ScopeAll}""{(extraScope ? "" : " selected")}>用得很少（不到最少对局数的卡，各版本全部分解）</option>
</select>
<span id=""hsKeepWrap""{(extraScope ? "" : @" style=""display: none;""")}>优先保留 <select id=""hsKeepFirst"">{keepOptions}</select></span>
<button onclick=""hsSaveSettings()"">保存</button></p>
<script>
function hsSaveSettings() {{
  var body = {{ minGames: Math.max(0, parseInt(document.getElementById('hsMinGames').value || '0', 10) || 0), scope: document.getElementById('hsScope').value, keepFirst: document.getElementById('hsKeepFirst').value }};
  fetch('/disenchant/settings', {{ method: 'POST', headers: {{ 'Content-Type': 'application/json', 'X-HsMod-Disenchant': 'confirm' }}, body: JSON.stringify(body) }})
    .then(r => r.text()).then(t => {{ if (t.trim() !== 'ok') alert(t); location.reload(); }})
    .catch(e => alert('保存失败：' + e));
}}
</script>";

                if (SceneMgr.Get().GetMode() != SceneMgr.Mode.COLLECTIONMANAGER)
                {
                    throw new Exception("请先进入收藏模式。");
                }
                var file = Utils.UsedCards.Load();
                if (file == null)
                {
                    throw new Exception($"找不到 {Utils.UsedCards.FilePath}，请先运行 tools/used_cards.py。");
                }
                int minGames = settings.minGames;
                var candidates = Utils.UsedCards.GetCandidates(file, settings);
                // 清单按版本算，页面上同一张卡的各个版本合成一行；提交时再拆回按版本的清单
                var rows = candidates.GroupBy(x => x.CardId)
                    .Select(g => new { Card = g.First(), Items = g.OrderBy(x => x.Premium).ToList(), Copies = g.Sum(x => x.Count), Dust = g.Sum(x => x.SellValue * x.Count) })
                    .OrderByDescending(x => x.Dust).ThenBy(x => x.Card.Name).ToList();

                // 扩展包筛选：只列清单里出现的扩展包，按扩展包编号（大致是发布顺序）排，默认全选。
                // 不记在浏览器里，每次打开页面都是全选；去掉勾的扩展包整行隐藏，行里的勾选也一并取消
                var sets = rows.GroupBy(x => x.Card.Set)
                    .Select(g => new { Id = (int)g.Key, Name = GameStrings.GetCardSetName(g.Key), Rows = g.Count(), Copies = g.Sum(x => x.Copies), Dust = g.Sum(x => x.Dust) })
                    .OrderBy(x => x.Id).ThenBy(x => x.Name).ToList();
                if (sets.Count > 0)
                {
                    string setFilter = $@"<div id=""hsSetFilter"" style=""margin: 0.5em 0; line-height: 1.8;""><b>扩展包</b>（显示 <span id=""hsShown"">{rows.Count}</span>/{rows.Count} 种卡）
<button onclick=""hsSetAll(true)"">全选</button> <button onclick=""hsSetAll(false)"">全不选</button><br />";
                    foreach (var set in sets)
                        setFilter += $@"<label style=""white-space: nowrap; margin-right: 1em;"" title=""{set.Copies} 张，{set.Dust} 尘""><input type=""checkbox"" class=""hsSet"" value=""{set.Id}"" checked autocomplete=""off"" onchange=""hsApplySets()"" />{System.Net.WebUtility.HtmlEncode(set.Name)}（{set.Rows}）</label> ";
                    setFilter += "</div><hr />";
                    body = body.Insert(setFilterAt, setFilter);
                }

                int totalCopies = candidates.Sum(x => x.Count);
                int totalDust = candidates.Sum(x => x.SellValue * x.Count);
                int usedCount = file.cards.Values.Count(x => Utils.UsedCards.IsUsed(x, minGames));
                string lastRun = file.runs?.LastOrDefault()?.date ?? "?";
                body += $"<li>常用卡名单：{usedCount} 个卡牌版本（最少对局数 {minGames}，名单更新于 {lastRun}，共 {file.runs?.Count ?? 0} 次）</li>";
                if (extraScope)
                    body += $"<li>多余张数：{rows.Count} 种卡，共 {totalCopies} 张{(minGames > 0 ? $"（只算不到 {minGames} 局的卡）" : "（不按对局数筛选）")}</li>";
                else
                    body += $"<li>用得很少：{rows.Count} 种卡，共 {totalCopies} 张（各版本全部分解）</li>";
                body += $"<li>全部分解可得奥术之尘：{totalDust}</li>";
                body += "<li>“出现过的卡组”：取对局数最多的那个模式和赛季里，用到这张卡最多的卡组类型。</li>";
                body += "<br />";

                // 分解：勾选、确认，再由游戏主线程逐行执行；刷新页面查看进度
                string blocked = Utils.Disenchanter.BlockedReason;
                bool running = Utils.Disenchanter.IsRunning;
                bool canSelect = !running && blocked == null && rows.Count > 0;
                if (running)
                    body += $"<p><b>正在分解，剩余 {Utils.Disenchanter.Remaining} 行。刷新页面查看进度。</b></p>";
                else if (blocked != null)
                    body += $"<p><b>{System.Net.WebUtility.HtmlEncode(blocked)}</b></p>";
                else if (canSelect)
                {
                    // 提交的是页面上勾选的那几张卡拆开后的各个版本（卡牌 ID + 版本 + 张数），服务器只分解其中仍在清单里、且张数没变的版本
                    // 游戏自带的 Newtonsoft.Json 是裁剪版，没有 StringEscapeHandling，自己把 HTML 字符转义成 \uXXXX，
                    // 这样卡名里出现 </script> 之类也不会跳出脚本。这些字符只会出现在 JSON 字符串里，转义后值不变。
                    string cardsJson = Newtonsoft.Json.JsonConvert.SerializeObject(rows.Select(x => new
                    {
                        name = x.Card.Name,
                        parts = string.Join("、", x.Items.Select(i => $"{Utils.UsedCards.PremiumName(i.Premium)} ×{i.Count}")),
                        kept = x.Card.Keep > 0 ? x.Card.KeptText : "",
                        count = x.Copies,
                        dust = x.Dust,
                        items = x.Items.Select(i => new { id = i.CardId, premium = i.Premium.ToString(), count = i.Count })
                    })).Replace("<", "\\u003c").Replace(">", "\\u003e").Replace("&", "\\u0026").Replace("'", "\\u0027");
                    // 确认窗口：列出要分解的每一张卡（版本、张数、保留、尘），点“确定分解”才提交
                    body += $@"<p><span id=""hsSummary"">已选 0 种卡</span>
<button id=""hsGo"" onclick=""hsDisenchant()"" disabled>分解所选</button></p>
<style>
#hsConfirm {{ position: fixed; inset: 0; background: rgba(0, 0, 0, 0.5); display: none; align-items: center; justify-content: center; z-index: 1000; }}
#hsConfirm .hsBox {{ background: Canvas; color: CanvasText; padding: 1em 1.5em; border-radius: 8px; max-width: min(48em, 92vw); max-height: 85vh; display: flex; flex-direction: column; }}
#hsConfirm .hsList {{ overflow: auto; margin: 0.5em 0; }}
#hsConfirm table {{ border-collapse: collapse; }}
#hsConfirm td, #hsConfirm th {{ padding: 0.2em 0.8em; text-align: left; white-space: nowrap; border-bottom: 1px solid rgba(128, 128, 128, 0.3); }}
#hsConfirm .hsButtons {{ text-align: right; }}
</style>
<div id=""hsConfirm""><div class=""hsBox"">
<b id=""hsConfirmTitle""></b>
<div class=""hsList""><table><thead><tr><th>卡牌名称</th><th>分解</th>{(extraScope ? "<th>保留</th>" : "")}<th>尘</th></tr></thead><tbody id=""hsConfirmRows""></tbody></table></div>
<p>分解不能撤销。</p>
<div class=""hsButtons""><button onclick=""hsCloseConfirm()"">取消</button> <button id=""hsConfirmGo"" onclick=""hsSubmit()"" style=""font-weight: bold;"">确定分解</button></div>
</div></div>
<script>
var hsCards = {cardsJson};
function hsSelected() {{
  return Array.from(document.querySelectorAll('tr.hsRow:not(.hsHidden) .hsPick:checked')).map(x => hsCards[+x.value]);
}}
function hsUpdate() {{
  var sel = hsSelected();
  var copies = sel.reduce((a, c) => a + c.count, 0), dust = sel.reduce((a, c) => a + c.dust, 0);
  document.getElementById('hsSummary').textContent = '已选 ' + sel.length + ' 种卡、' + copies + ' 张、' + dust + ' 尘';
  document.getElementById('hsGo').disabled = sel.length === 0;
  var all = document.getElementById('hsAll');
  var visible = document.querySelectorAll('tr.hsRow:not(.hsHidden) .hsPick').length;
  if (all) all.checked = visible > 0 && sel.length === visible;
}}
function hsToggleAll(on) {{
  document.querySelectorAll('tr.hsRow:not(.hsHidden) .hsPick').forEach(x => x.checked = on);
  hsUpdate();
}}
var hsPending = null;
function hsDisenchant() {{
  var sel = hsSelected();
  if (sel.length === 0) return;
  var copies = sel.reduce((a, c) => a + c.count, 0), dust = sel.reduce((a, c) => a + c.dust, 0);
  document.getElementById('hsConfirmTitle').textContent = '确定分解以下 ' + sel.length + ' 种卡、共 ' + copies + ' 张（' + dust + ' 尘）吗？';
  var tbody = document.getElementById('hsConfirmRows');
  tbody.innerHTML = '';
  sel.forEach(function (c) {{
    var tr = document.createElement('tr');
    [c.name, c.parts].concat({(extraScope ? "[c.kept]" : "[]")}).concat([c.dust]).forEach(function (v) {{
      var td = document.createElement('td');
      td.textContent = v;
      tr.appendChild(td);
    }});
    tbody.appendChild(tr);
  }});
  hsPending = sel;
  document.getElementById('hsConfirm').style.display = 'flex';
  document.getElementById('hsConfirmGo').focus();
}}
function hsCloseConfirm() {{
  hsPending = null;
  document.getElementById('hsConfirm').style.display = 'none';
}}
function hsSubmit() {{
  var sel = hsPending;
  if (!sel) return;
  hsCloseConfirm();
  fetch('/disenchant', {{ method: 'POST', headers: {{ 'Content-Type': 'application/json', 'X-HsMod-Disenchant': 'confirm' }}, body: JSON.stringify([].concat.apply([], sel.map(c => c.items))) }})
    .then(r => r.text()).then(t => {{ alert(t); location.reload(); }})
    .catch(e => alert('提交失败：' + e));
}}
document.addEventListener('keydown', function (e) {{ if (e.key === 'Escape' && hsPending) hsCloseConfirm(); }});
// 浏览器刷新后可能按位置恢复勾选，而行已经变了：载入时一律清空
window.addEventListener('DOMContentLoaded', () => hsToggleAll(false));
</script>";
                }
                var results = Utils.Disenchanter.GetResults();
                if (results.Count > 0)
                {
                    body += "<p>本次分解记录：</p><ul>";
                    foreach (string line in results) body += $"<li>{System.Net.WebUtility.HtmlEncode(line)}</li>";
                    body += "</ul>";
                }
                body += "<hr />";

                string selectHeader = canSelect ? @"<th><input type=""checkbox"" id=""hsAll"" autocomplete=""off"" onclick=""hsToggleAll(this.checked)"" title=""全选"" /></th>" : "";
                // 出现过（对局数 > 0）的行标浅黄色；隔行底色、鼠标悬停整行高亮，方便横向对照
                string temp = @"<style>
table.hsTable tr.hsRow.hsAlt { background: rgba(128, 128, 128, 0.07); }
table.hsTable tr.hsRow.hsHidden { display: none; }
table.hsTable tr.hsRow.hsSeen { background: rgba(255, 200, 0, 0.22); }
table.hsTable tr.hsRow:hover { background: rgba(80, 160, 255, 0.25); }
table.hsTable th[draggable=true] { cursor: move; }
table.hsTable th.hsDragOver { outline: 2px dashed rgba(80, 160, 255, 0.9); }
</style>";
                temp += $@"<table class=""hsTable"" border=0 style=""text-align: center;""><tr>{selectHeader}<th>卡牌名称</th><th>类型</th><th>费用</th><th>身材</th><th style=""min-width: 16em;"">描述</th><th class=""hsSort"" data-key=""rarity"" data-label=""稀有度"" onclick=""hsSortBy('rarity')"" style=""cursor: pointer;"">稀有度 ⇅</th><th class=""hsSort"" data-key=""set"" data-label=""扩展包"" onclick=""hsSortBy('set')"" style=""cursor: pointer;"">扩展包 ⇅</th><th>拥有</th><th>保留</th><th>分解</th><th class=""hsSort"" data-key=""dust"" data-label=""可得尘"" onclick=""hsSortBy('dust')"" style=""cursor: pointer;"">可得尘 ⇅</th><th class=""hsSort"" data-key=""games"" data-label=""最高对局数"" onclick=""hsSortBy('games')"" style=""cursor: pointer;"">最高对局数 ⇅</th><th>出现过的卡组</th></tr>";
                // HSReplay 的页面语言跟着 HsMod 的语言：简体 zh-hans，繁体 zh-hant，其他用默认（英文）
                string hsReplayLang = pluginLanague.Value == Locale.zhCN ? "zh-hans/" : pluginLanague.Value == Locale.zhTW ? "zh-hant/" : "";
                for (int i = 0; i < rows.Count; i++)
                {
                    var card = rows[i].Card;
                    // data-* 用于点表头排序：稀有度按 普通<稀有<史诗<传说，扩展包按游戏里的扩展包编号（大致是发布顺序）
                    temp += $@"<tr class=""hsRow{(card.MaxGames > 0 ? " hsSeen" : "")}"" data-rarity=""{(int)card.Rarity}"" data-set=""{(int)card.Set}"" data-setname=""{System.Net.WebUtility.HtmlEncode(GameStrings.GetCardSetName(card.Set))}"" data-games=""{card.MaxGames}"" data-dust=""{rows[i].Dust}"" data-order=""{i}"">";
                    if (canSelect) temp += $@"<td><input type=""checkbox"" class=""hsPick"" autocomplete=""off"" value=""{i}"" onchange=""hsUpdate()"" /></td>";
                    // 卡名链接到 HSReplay 的卡牌页，那里列出用到这张卡的卡组
                    temp += $@"<td><a href=""https://hsreplay.net/{hsReplayLang}cards/{card.DbfId}/#tab=recommended-decks"" target=""_blank"" rel=""noopener noreferrer"" title=""在 HSReplay 查看用到这张卡的卡组"">{System.Net.WebUtility.HtmlEncode(card.Name)}</a></td>";
                    temp += $"<td>{CardTypeName(card.CardType)}</td>";
                    temp += $"<td>{card.Cost}</td>";
                    temp += $"<td>{card.Stats}</td>";
                    temp += $@"<td style=""text-align: left; white-space: normal;"">{CardTextHtml(card.Text)}</td>";
                    temp += $"<td>{RarityName(card.Rarity)}</td>";
                    temp += $"<td>{System.Net.WebUtility.HtmlEncode(GameStrings.GetCardSetName(card.Set))}</td>";
                    var ownedParts = new List<string>();
                    if (card.NormalCount > 0) ownedParts.Add($"普通 {card.NormalCount}");
                    if (card.GoldenCount > 0) ownedParts.Add($"金卡 {card.GoldenCount}");
                    if (card.SignatureCount > 0) ownedParts.Add($"异画 {card.SignatureCount}");
                    if (card.DiamondCount > 0) ownedParts.Add($"钻石 {card.DiamondCount}");
                    temp += $@"<td style=""white-space: nowrap;"">{string.Join("<br />", ownedParts)}</td>";
                    temp += $@"<td style=""white-space: nowrap;"">{(card.Keep > 0 ? card.KeptText.Replace("、", "<br />") : "")}</td>";
                    temp += $@"<td style=""white-space: nowrap;"">{string.Join("<br />", rows[i].Items.Select(x => $"{Utils.UsedCards.PremiumName(x.Premium)} {x.Count}"))}</td>";
                    temp += $"<td>{rows[i].Dust}</td>";
                    temp += $"<td>{(card.MaxGames > 0 ? $"{card.MaxGames}（{System.Net.WebUtility.HtmlEncode(card.GamesKey)}）" : "0")}</td>";
                        string decks = card.MaxGames > 0 && card.Decks != null && card.Decks.Count > 0
                        ? string.Join("<br />", card.Decks.Select(d => $"{System.Net.WebUtility.HtmlEncode(d.Key)}（{d.Value}）"))
                        : "";
                    temp += $@"<td style=""text-align: left; white-space: nowrap;"">{decks}</td>";
                    temp += "</tr>";
                }
                temp += "</table>";
                // 点“稀有度”“扩展包”“可得尘”“最高对局数”表头排序，再点一次反过来；勾选框跟着行走，value 还是原来的序号
                temp += @"<script>
// 隔行底色按显示出来的行算，筛掉的行不占位置；排序、筛选后都要重新算
function hsStripe() {
  var n = 0;
  document.querySelectorAll('tr.hsRow').forEach(function (row) {
    row.classList.toggle('hsAlt', !row.classList.contains('hsHidden') && n++ % 2 === 1);
  });
}
function hsApplySets() {
  var on = {};
  document.querySelectorAll('.hsSet').forEach(function (x) { if (x.checked) on[x.value] = true; });
  var shown = 0;
  document.querySelectorAll('tr.hsRow').forEach(function (row) {
    var show = !!on[row.dataset.set];
    row.classList.toggle('hsHidden', !show);
    if (show) shown++;
    else { var pick = row.querySelector('.hsPick'); if (pick) pick.checked = false; }
  });
  var label = document.getElementById('hsShown');
  if (label) label.textContent = shown;
  hsStripe();
  if (typeof hsUpdate === 'function') hsUpdate();
}
function hsSetAll(on) {
  document.querySelectorAll('.hsSet').forEach(function (x) { x.checked = on; });
  hsApplySets();
}
hsStripe();
var hsSortState = { key: null, desc: false };
function hsSortBy(key) {
  hsSortState.desc = hsSortState.key === key ? !hsSortState.desc : false;
  hsSortState.key = key;
  var rows = Array.from(document.querySelectorAll('tr.hsRow'));
  if (rows.length === 0) return;
  var parent = rows[0].parentNode;
  rows.sort(function (a, b) {
    var r = (+a.dataset[key]) - (+b.dataset[key]);
    if (r === 0 && key === 'set') r = a.dataset.setname.localeCompare(b.dataset.setname);
    if (hsSortState.desc) r = -r;
    return r !== 0 ? r : (+a.dataset.order) - (+b.dataset.order);
  });
  rows.forEach(function (row) { parent.appendChild(row); });
  hsStripe();
  document.querySelectorAll('th.hsSort').forEach(function (th) {
    th.textContent = th.dataset.label + (th.dataset.key === key ? (hsSortState.desc ? ' ▼' : ' ▲') : ' ⇅');
  });
}
// 拖动表头调整列顺序；顺序按列的原始序号存在浏览器里（localStorage），下次打开照旧
(function () {
  var table = document.querySelector('table.hsTable');
  if (!table) return;
  var header = table.rows[0];
  for (var c = 0; c < header.cells.length; c++) {
    header.cells[c].dataset.col = c;
    header.cells[c].draggable = true;
  }
  function moveColumn(from, to) {
    if (from === to) return;
    Array.from(table.rows).forEach(function (row) {
      var cell = row.cells[from], ref = row.cells[to];
      if (!cell || !ref) return;
      row.insertBefore(cell, from < to ? ref.nextSibling : ref);
    });
  }
  function saveOrder() {
    try { localStorage.setItem('hsDisenchantCols', JSON.stringify(Array.from(header.cells).map(function (th) { return th.dataset.col; }))); } catch (e) {}
  }
  try {
    var saved = JSON.parse(localStorage.getItem('hsDisenchantCols') || 'null');
    if (saved && saved.length === header.cells.length) {
      saved.forEach(function (col, pos) {
        var from = Array.from(header.cells).findIndex(function (th) { return th.dataset.col === String(col); });
        if (from >= 0) moveColumn(from, pos);
      });
    }
  } catch (e) {}
  var dragFrom = -1;
  Array.from(header.cells).forEach(function (th) {
    th.addEventListener('dragstart', function (e) { dragFrom = th.cellIndex; e.dataTransfer.effectAllowed = 'move'; e.dataTransfer.setData('text/plain', ''); });
    th.addEventListener('dragover', function (e) { e.preventDefault(); th.classList.add('hsDragOver'); });
    th.addEventListener('dragleave', function () { th.classList.remove('hsDragOver'); });
    th.addEventListener('drop', function (e) {
      e.preventDefault();
      th.classList.remove('hsDragOver');
      if (dragFrom >= 0) { moveColumn(dragFrom, th.cellIndex); saveOrder(); }
      dragFrom = -1;
    });
  });
})();
</script>";
                body += temp;
            }
            catch (Exception ex)
            {
                body += $@"无法生成分解预览：<br /><p style=""white-space: pre-line;"">{System.Net.WebUtility.HtmlEncode(ex.Message)}</p><br />";
            }
            return Template("Disenchant", body);
        }

        private static string CardTypeName(TAG_CARDTYPE type)
        {
            switch (type)
            {
                case TAG_CARDTYPE.MINION: return "随从";
                case TAG_CARDTYPE.SPELL: return "法术";
                case TAG_CARDTYPE.WEAPON: return "武器";
                case TAG_CARDTYPE.HERO: return "英雄";
                case TAG_CARDTYPE.LOCATION: return "地标";
                default: return type.ToString();
            }
        }

        // 卡牌描述：去掉 [x] 和换行，只保留加粗/斜体，其余全部转义
        private static string CardTextHtml(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Replace("[x]", "").Replace("\r", "");
            // 和游戏一样：中日文的换行直接去掉，其他语言换成空格
            text = System.Text.RegularExpressions.Regex.Replace(text, @"(?<=[\u3000-\u9fff\uff00-\uffef])\n|\n(?=[\u3000-\u9fff\uff00-\uffef])", "");
            text = text.Replace("\n", " ");
            // 只去掉真正像标签的 <xxx>（保留 b/i），单独的“<”不动，以免吞掉后面的文字
            text = System.Text.RegularExpressions.Regex.Replace(text, @"<(?!/?[bi]>)/?[A-Za-z][^<>]*>", "");
            string html = System.Net.WebUtility.HtmlEncode(text);
            foreach (string tag in new[] { "b", "i", "/b", "/i" })
                html = html.Replace($"&lt;{tag}&gt;", $"<{tag}>");
            return html.Trim();
        }

        private static string RarityName(TAG_RARITY rarity)
        {
            switch (rarity)
            {
                case TAG_RARITY.COMMON: return "普通";
                case TAG_RARITY.RARE: return "稀有";
                case TAG_RARITY.EPIC: return "史诗";
                case TAG_RARITY.LEGENDARY: return "传说";
                default: return rarity.ToString();
            }
        }

        public static StringBuilder MercenariesLettucePage()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(@"<h3 style=""text-align: center;"">佣兵关卡</h3>");

            try
            {
                string temp = @"<table border=0 style=""text-align: center;""><tr>";
                temp += "<th>索引</th>";
                temp += "<th>位置</th>";
                temp += "<th>名称</th>";
                temp += "<th>难度</th>";
                temp += "<th>碎片1</th>";
                temp += "<th>碎片2</th>";
                temp += "<th>碎片3</th>";
                temp += "</tr>";
                builder.Append(temp);

                foreach (var record in GameDbf.LettuceBounty.GetRecords().OrderBy(x => x.ID).ToList())
                {
                    if (record != null)
                    {
                        bool isComplete = MercenariesDataUtil.IsBountyComplete(record.ID);
                        temp = "<tr>";
                        temp += (isComplete ? "<td>" : "<td style=\"color:#FF4136\">") + $"{record.ID}</td>";
                        temp += (isComplete ? "<td>" : "<td style=\"color:#FF4136\">") + $"{record.BountySetRecord.Name.GetString()}</td>";
                        temp += (isComplete ? "<td>" : "<td style=\"color:#FF4136\">") + $"{GameDbf.Card.GetRecord(record.FinalBossCardId).Name.GetString()}</td>";
                        temp += (isComplete ? "<td>" : "<td style=\"color:#FF4136\">") + (record.Heroic ? "英雄" : "普通") + "</td>";

                        foreach (var finalReward in record.FinalBossRewards)
                        {
                            foreach (var merc in GameDbf.LettuceMercenary.GetRecords())
                            {

                                if (merc != null && merc.ID == finalReward.RewardMercenaryId)
                                {
                                    switch ((TAG_RARITY)merc.Rarity)
                                    {
                                        case TAG_RARITY.LEGENDARY:
                                            temp += $@"<td style=""color:#FFCC00"">{merc.MercenaryArtVariations[0].CardRecord.Name.GetString()}</td>";
                                            break;
                                        case TAG_RARITY.EPIC:
                                            temp += $@"<td style=""color:#CC99CC"">{merc.MercenaryArtVariations[0].CardRecord.Name.GetString()}</td>";
                                            break;
                                        case TAG_RARITY.RARE:
                                            temp += $@"<td style=""color:#99CCFF"">{merc.MercenaryArtVariations[0].CardRecord.Name.GetString()}</td>";
                                            break;
                                        default:
                                            temp += $@"<td>{merc.MercenaryArtVariations[0].CardRecord.Name.GetString()}</td>";
                                            break;
                                    }
                                    break;
                                }
                            }

                        }

                        temp += "</tr>";
                        builder.Append(temp);
                    }

                }
                builder.Append("</table>");
            }
            catch (Exception ex)
            {
                builder.Append($@"佣兵关卡信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p><br />");
            }
            finally
            {
                Utils.LeakInfo.Mercenaries();
            }
            return Template(builder, "Mercenaries");
        }
        public static StringBuilder SkinsPage()
        {

            StringBuilder builder = new StringBuilder();
            string body = @"<h3 style=""text-align: center;"">皮肤信息</h3>";
            builder.Append(body);

            body = "<h4>宠物</h4>";
            try
            {
                string temp = @"<table border=0 style=""text-align: center;""><tr>";

                temp += "<th>索引</th>";
                temp += "<th>宠物</th>";
                temp += "<th>名称</th>";
                temp += "</tr>";

                foreach (var record in GameDbf.PetVariant.GetRecords().OrderBy(x => x.ID).ToList())
                {
                    if (record != null)
                    {
                        temp += "<tr>";
                        temp += $"<td>{record.ID}</td>";
                        temp += $"<td>{record.PetId}</td>";

                        temp += $"<td>{record.Name.GetString()}</td>";
                        temp += "</tr>";
                    }

                }

                temp += "</table>";
                body += temp;
            }
            catch (Exception ex)
            {
                body += $@"宠物信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p>";
            }
            finally
            {
                body += "<br /><hr />";
            }
            builder.Append(body);



            body = "<h4>幸运币</h4>";
            try
            {
                string temp = @"<table border=0 style=""text-align: center;""><tr>";
                temp += "<th>索引</th>";
                temp += "<th>名称</th>";
                temp += "</tr>";

                foreach (var record in GameDbf.CosmeticCoin.GetRecords().OrderBy(x => x.ID).ToList())
                {
                    if (record != null)
                    {
                        temp += "<tr>";
                        temp += $"<td>{record.CardId}</td>";
                        temp += $"<td>{record.Name.GetString()}</td>";
                        temp += "</tr>";
                    }

                }
                temp += "</table>";
                body += temp;
            }
            catch (Exception ex)
            {
                body += $@"幸运币信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p>";
            }
            finally
            {
                body += "<br /><hr />";
            }
            builder.Append(body);


            body = "<h4>卡背</h4>";
            try
            {
                string temp = @"<table border=0 style=""text-align: center;""><tr>";
                temp += "<th>索引</th>";
                temp += "<th>名称</th>";
                temp += "</tr>";

                foreach (var record in GameDbf.CardBack.GetRecords().OrderBy(x => x.ID).ToList())
                {
                    if (record != null)
                    {
                        temp += "<tr>";
                        temp += $"<td>{record.ID}</td>";
                        temp += $"<td>{record.Name.GetString()}</td>";
                        temp += "</tr>";
                    }
                }
                temp += "</table>";
                body += temp;
            }
            catch (Exception ex)
            {
                body += $@"卡背信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p>";
            }
            finally
            {
                body += "<br /><hr />";
            }
            builder.Append(body);


            body = "<h4>酒馆战斗面板</h4>";
            try
            {
                string temp = @"<table border=0 style=""text-align: center;""><tr>";
                temp += "<th>索引</th>";
                temp += "<th>名称</th>";
                temp += "</tr>";

                foreach (var record in GameDbf.BattlegroundsBoardSkin.GetRecords().OrderBy(x => x.ID).ToList())
                {
                    if (record != null)
                    {
                        temp += "<tr>";
                        temp += $"<td>{record.ID}</td>";
                        temp += $"<td>{record.CollectionName.GetString()}</td>";
                        temp += "</tr>";
                    }
                }
                temp += "</table>";
                body += temp;
            }
            catch (Exception ex)
            {
                body += $@"酒馆战斗面板信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p>";
            }
            finally
            {
                body += "<br /><hr />";
            }
            builder.Append(body);


            body = "<h4>酒馆终结特效</h4>";
            try
            {
                string temp = @"<table border=0 style=""text-align: center;""><tr>";
                temp += "<th>索引</th>";
                temp += "<th>名称</th>";
                temp += "</tr>";

                foreach (var record in GameDbf.BattlegroundsFinisher.GetRecords().OrderBy(x => x.ID).ToList())
                {
                    if (record != null)
                    {
                        temp += "<tr>";
                        temp += $"<td>{record.ID}</td>";
                        temp += $"<td>{record.CollectionName.GetString()}</td>";
                        temp += "</tr>";
                    }
                }
                temp += "</table>";
                body += temp;
            }
            catch (Exception ex)
            {
                body += $@"酒馆终结特效信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p>";
            }
            finally
            {
                body += "<br /><hr />";
                //Utils.LeakInfo.Skins();
            }
            builder.Append(body);


            body = "<h4>英雄</h4>";
            try
            {
                string temp = @"<table border=0 style=""text-align: center;""><tr>";
                temp += "<th>索引</th>";
                temp += "<th>名称</th>";
                temp += "<th>类型</th>";
                temp += "</tr>";

                foreach (var record in GameDbf.CardHero.GetRecords().OrderBy(x => x.HeroType).ToList())
                {
                    if (record != null)
                    {
                        temp += "<tr>";
                        temp += $"<td>{record.CardId}</td>";
                        temp += $"<td>{GameDbf.Card.GetRecord(record.CardId).Name.GetString()}</td>";
                        switch (record.HeroType)
                        {
                            case Assets.CardHero.HeroType.BATTLEGROUNDS_HERO:
                                temp += "<td>酒馆英雄</td>";
                                break;
                            case Assets.CardHero.HeroType.BATTLEGROUNDS_GUIDE:
                                temp += "<td>酒馆鲍勃</td>";
                                break;
                            default:
                                temp += "<td>对战英雄</td>";
                                break;
                        }
                        temp += "</tr>";
                    }
                }
                temp += "</table>";
                body += temp;
            }
            catch (Exception ex)
            {
                body += $@"英雄信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p>";
            }
            finally
            {
                body += "<br /><hr />";
                Utils.LeakInfo.Skins();
            }
            builder.Append(body);

            return Template(builder, "Skins");
        }

        public static StringBuilder MercenariesPage()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(@"<h3 style=""text-align: center;"">佣兵收藏</h3>");
            try
            {
                if (CollectionManager.Get() == null)
                {
                    throw new Exception();
                }
                string temp = @"<table border=0 style=""text-align: center;""><tr>";
                temp += "<th>名称</th>";
                temp += "<th>等级</th>";
                temp += "<th>硬币</th>";
                temp += "<th>状态</th>";
                temp += "<th>技能1</th>";
                temp += "<th>技能2</th>";
                temp += "<th>技能3</th>";
                temp += "<th>装备1</th>";
                temp += "<th>装备2</th>";
                temp += "<th>装备3</th>";
                temp += "</tr>";
                builder.Append(temp);

                foreach (var merc in CollectionManager.Get().FindMercenaries(null, null, null, null, null).m_mercenaries
                                    .OrderByDescending(x => x.m_owned)
                                    //.ThenByDescending(x => Utils.IsMercenaryFullyUpgraded(x))
                                    .ThenByDescending(x => x.m_isFullyUpgraded)
                                    .ThenByDescending(x => x.m_level)
                                    .ThenByDescending(x => Utils.CalcMercenaryCoinNeed(x))
                                    .ThenByDescending(x => x.m_currencyAmount)
                                    .ToList())
                {
                    if (merc != null)
                    {
                        temp = "<tr>";
                        switch (merc.m_rarity)
                        {
                            case TAG_RARITY.LEGENDARY:
                                temp += $@"<td style=""color:#FFCC00"">{merc.m_mercName}</td>";
                                break;
                            case TAG_RARITY.EPIC:
                                temp += $@"<td style=""color:#CC99CC"">{merc.m_mercName}</td>";
                                break;
                            case TAG_RARITY.RARE:
                                temp += $@"<td style=""color:#99CCFF"">{merc.m_mercName}</td>";
                                break;
                            default:
                                temp += $@"<td>{merc.m_mercName}</td>";
                                break;
                        }

                        temp += $"<td>{merc.m_level}</td>";

                        temp += $"<td>{merc.m_currencyAmount}</td>";
                        //temp += $"<td>{GameStrings.GetRoleName(merc.m_role)}</td>";
                        if (!merc.m_owned)
                        {
                            temp += "<td>" + ((merc.GetCraftingCost() - merc.m_currencyAmount > 0) ? $"制作需要{merc.GetCraftingCost() - merc.m_currencyAmount}硬币" : "可制作！") + "</td>";
                        }
                        //else if (Utils.IsMercenaryFullyUpgraded(merc))
                        else if (merc.m_isFullyUpgraded)
                        {
                            temp += "<td>全满！(+1+5)</td>";
                        }
                        else
                        {
                            long coinNeed = Utils.CalcMercenaryCoinNeed(merc);
                            if (coinNeed != 8192)
                                temp += $"<td>距离全满还需硬币：{coinNeed}</td>";
                            else
                            {
                                temp += $"<td>可升级至全满！</td>";
                            }
                        }

                        foreach (var ability in merc.m_abilityList)
                        {
                            if (ability != null)
                                temp += "<td>" + ability.GetCardName() + "</td>";
                        }
                        foreach (var equipment in merc.m_equipmentList)
                        {
                            if (equipment != null)
                                temp += (equipment.Owned ? "<td>" : "<td style=\"color:#FF4136\">") + equipment.GetCardName() + "</td>";
                        }

                        builder.Append(temp);

                        builder.Append("</tr>");
                    }
                }
                builder.Append("</table>");
            }
            catch (Exception ex)
            {
                builder.Append($@"佣兵收藏信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p>");
            }
            finally
            {
                builder.Append("<br />");
            }
            return Template(builder, "Mercenaries", false);
        }

        public static StringBuilder PackPage()
        {
            string body = @"<h3 style=""text-align: center;"">卡包信息</h3>";
            string temp = @"<table border=0 style=""text-align: center;""><tr>";
            temp += "<th>索引</th>";
            temp += "<th>名称</th>";
            temp += "<th>已开</th>";
            temp += "<th>剩余</th>";
            temp += "</tr>";

            int totalOpened = 0;
            int totalRemain = 0;

            try
            {
                foreach (var booster in GameDbf.Booster.GetRecords().OrderBy(x => x.ID).ToList())
                {
                    if (booster != null)
                    {
                        //Enum.GetValues(typeof(BoosterDbId))
                        string name = booster.Name.GetString();
                        name = (name != "" && name != null) ? name : Enum.GetName(typeof(BoosterDbId), booster.ID);
                        if (name == "" || name == null)
                        {
                            var Dbids = Enum.GetNames(typeof(BoosterDbId)).ToList();
                            if (booster.ID < Dbids.Count)
                            {
                                name = Dbids[booster.ID];
                            }
                            else
                            {
                                name = "未知";
                            }

                        }
                        temp += "<tr>";
                        temp += $"<td>{booster.ID}</td>";
                        temp += $"<td>{name}</td>";
                        int opened = BoosterPackUtils.GetBoosterOpenedCount((int)booster.ID);
                        int remainCount = BoosterPackUtils.GetBoosterCount((int)booster.ID);
                        totalOpened += opened;
                        totalRemain += remainCount;
                        temp += "<td>" + ((opened == 0) ? "-" : opened.ToString()) + "</td>";
                        temp += "<td>" + ((remainCount == 0) ? "-" : remainCount.ToString()) + "</td>";
                        temp += "</tr>";
                    }
                }
                body += temp;
                body += $"</table><br /><p>您一共开了{totalOpened}包，目前还有{totalRemain}包未开。</p>";
            }
            catch (Exception ex)
            {
                body += $@"卡包信息获取异常<br /><p style=""white-space: pre-line;"">{ex}</p>";
            }
            finally
            {
                body += "<br />";
            }
            return Template("Pack", body);
        }

        public static StringBuilder MatchLogPage()
        {
            StringBuilder builder = new StringBuilder();
            if (!System.IO.File.Exists(CommandConfig.hsMatchLogPath)) return Template(builder.Append("对局文件不存在！"), "MatchLog");
            else builder.Append(@"<h3 style=""text-align: center;"">对局记录</h3>");

            try
            {
                string temp = @"<table border=0 style=""text-align: center;""><tr>";
                temp += "<th>结束时间</th>";
                temp += "<th>对局结果</th>";
                temp += "<th>当前排名</th>";
                temp += "<th>游戏模式</th>";
                temp += "<th>你的对手</th>";
                temp += "<th>玩家信息</th>";
                temp += "</tr>";
                builder.Append(temp);

                foreach (string line in System.IO.File.ReadLines(CommandConfig.hsMatchLogPath).Reverse())
                {
                    temp = "";
                    if (line != String.Empty)
                    {
                        temp += "<tr>";
                        string[] lineSplit = line.Split(',');
                        for (int i = 0; i < lineSplit.Length; i++)
                        {
                            if (i == 1 && lineSplit[i].Length > 0)
                            {
                                if (lineSplit[i] == "胜利") temp += $"<td style=\"color:#01FF70\">胜利</td>";
                                else if (lineSplit[i] == "失败") temp += $"<td style=\"color:#FF4136\">失败</td>";
                                else if (lineSplit[i] == "未知" || lineSplit[i] == "平局") temp += $"<td>{lineSplit[i]}</td>";
                                else if (lineSplit[i] == "第一名") temp += $"<td style=\"color:#01FF70\">第一名</td>";
                                else if (lineSplit[i] == "第二名") temp += $"<td style=\"color:#01FF70\">第二名</td>";
                                else if (lineSplit[i] == "第三名") temp += $"<td style=\"color:#01FF70\">第三名</td>";
                                else if (lineSplit[i] == "第四名") temp += $"<td style=\"color:#01FF70\">第四名</td>";
                                else if (lineSplit[i] == "第五名") temp += $"<td style=\"color:#FF4136\">第五名</td>";
                                else if (lineSplit[i] == "第六名") temp += $"<td style=\"color:#FF4136\">第六名</td>";
                                else if (lineSplit[i] == "第七名") temp += $"<td style=\"color:#FF4136\">第七名</td>";
                                else if (lineSplit[i] == "第八名") temp += $"<td style=\"color:#FF4136\">第八名</td>";
                                else if (int.Parse(lineSplit[i]) > 0) temp += $"<td style=\"color:#01FF70\">+{int.Parse(lineSplit[i])}</td>";
                                else if (int.Parse(lineSplit[i]) < 0) temp += $"<td style=\"color:#FF4136\">{lineSplit[i]}</td>";
                                else temp += $"<td>{lineSplit[i]}</td>";
                            }
                            else temp += $"<td>{lineSplit[i]}</td>";
                        }
                        temp += "</tr>";
                    }
                    builder.Append(temp);
                }
            }
            catch (Exception ex)
            {
                builder.Append($@"</table>日志解析异常<br /><p style=""white-space: pre-line;"">{ex}</p>");
            }
            finally
            {
                builder.Append("</table>");
            }
            return Template(builder, "MatchLog", false);
        }

        public static StringBuilder AlivePage()
        {
            return new StringBuilder().Append($"{{\"pid\":{System.Diagnostics.Process.GetCurrentProcess()?.Id},\"login\":\"{Utils.CacheLoginStatus}\"}}");
        }

        public static StringBuilder ConfigPage()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine(@"<h3 style=""text-align: center;"">" + LocalizationManager.GetLangValue("config.page.title") + "</h3>");

            string configHtml = FileManager.ReadEmbeddedFile("./WebResources/config.html");
            configHtml = configHtml
                .Replace("{config.page.language}", LocalizationManager.GetLangValue("config.page.language"))
                .Replace("{config.page.lang.auto}", LocalizationManager.GetLangValue("config.page.lang.auto"))
                .Replace("{config.page.search}", LocalizationManager.GetLangValue("config.page.search"))
                .Replace("{config.page.success}", LocalizationManager.GetLangValue("config.page.success"))
                .Replace("{config.page.error}", LocalizationManager.GetLangValue("config.page.error"))
                .Replace("{config.page.advanced}", LocalizationManager.GetLangValue("config.page.advanced"))
                .Replace("{config.page.warning}", LocalizationManager.GetLangValue("config.page.warning"))
                .Replace("{config.page.warning.desc}", LocalizationManager.GetLangValue("config.page.warning.desc"))
                .Replace("{config.page.cancel}", LocalizationManager.GetLangValue("config.page.cancel"))
                .Replace("{config.page.confirm}", LocalizationManager.GetLangValue("config.page.confirm"));

            builder.AppendLine(configHtml);
            return Template(builder, "Config");
        }

        public static StringBuilder BepInExLogPage(int lines = -1)
        {
            string logPath = Path.Combine(BepInEx.Paths.BepInExRootPath, "LogOutput.log");
            StringBuilder output = new StringBuilder().Append("");

            if (File.Exists(logPath))
            {
                try
                {
                    if (lines <= 0)
                    {
                        // 以共享模式打开文件
                        using (FileStream fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        {
                            using (StreamReader reader = new StreamReader(fs))
                            {
                                string content = reader.ReadToEnd();
                                output.Append(content);
                            }
                        }
                    }
                    else
                    {
                        output.Append(Utils.ReadLastLine(logPath, 666));
                    }
                }
                catch (Exception ex)
                {
                    output.Append(ex.Message);
                }
            }
            return output;
        }
        public static StringBuilder HsModCfgPage(string cfg)
        {
            string cfgPath = Path.Combine(BepInEx.Paths.ConfigPath, CommandConfig.GlobalHSUnitID, cfg);
            StringBuilder output = new StringBuilder().Append("");

            if (File.Exists(cfgPath))
            {
                try
                {
                    // 以共享模式打开文件
                    using (FileStream fs = new FileStream(cfgPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        using (StreamReader reader = new StreamReader(fs))
                        {
                            string content = reader.ReadToEnd();
                            output.Append(content);
                        }
                    }
                }
                catch (Exception ex)
                {
                    output.Append(ex.Message);
                }
            }
            return output;
        }
    }
}
