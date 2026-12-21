using System;
using System.Collections.Generic;
using WCSharp.Api;
using static WCSharp.Api.Common;

/// <summary>
/// This class handles Awarding functionality.
/// </summary>
public static class AwardManager
{
    private static trigger AwardTrigger = trigger.Create();

    /// <summary>
    /// Gives the player an award and enables the ability for them to use.
    /// </summary>
    /// <param name="player">The Player</param>
    /// <param name="award">The Awards.{award} that you're handing out.</param>
    /// <param name="earnedPrompt">Whether or not to show the player has earned prompt or not.</param>
    /// <returns>True only if the award was newly given; false if they already had it, can't earn it, or it doesn't exist.</returns>
    public static bool GiveReward(player player, string award, bool earnedPrompt = true)
    {
        // Check if the player already has the award
        if (!Globals.ALL_KITTIES[player].CanEarnAwards) return false;
        var awardsList = Globals.ALL_KITTIES[player].CurrentStats.ObtainedAwards;

        if (awardsList.Contains(award))
            return false;

        var saveData = Globals.ALL_KITTIES[player].SaveData;
        var reward = RewardsManager.Rewards.Find(x => x.SystemRewardName() == award.ToString());

        if (reward == null)
        {
            Console.WriteLine("Reward not found.");
            return false;
        }

        RewardHelper.UpdateNestedProperty(saveData.GameAwardsSorted, reward.TypeSorted, award, 1);

        EnableAbility(player, award);

        // if a save streak award like red lightning or patriotic lightning, then we'll play a sound according if its that save streak.
        if (award == nameof(saveData.GameAwardsSorted.Trails.RedLightning))
        {
            SoundManager.PlayGodlikeSound();
        }
        else if(award == nameof(saveData.GameAwardsSorted.Wings.PatrioticTendrils))
        {
            SoundManager.PlayHolyShitSound();
        }


        if (earnedPrompt)
            QueueEarnedMessage(player, reward, award);
        awardsList.Add(award); // always recorded, so nothing re-awards (or re-announces) it again this game.
        return true;
    }

    // Awards that land within a short window are folded into one announcement (1 line, or 2 for big batches).
    private const float EARNED_BATCH_SECONDS = 1.5f;
    private const int EARNED_INLINE_MAX = 3;
    private static readonly List<string>[] pendingEarned = new List<string>[32];
    private static readonly timer[] earnedTimers = new timer[32];

    private static void QueueEarnedMessage(player player, Reward reward, string award)
    {
        var id = player.Id;
        var name = reward.GetRewardName();
        // ex: PurpleFire should be Purple Fire (fallback if the ability has no tooltip)
        if (string.IsNullOrEmpty(name)) name = Utility.FormatAwardName(award);

        var list = pendingEarned[id];
        if (list == null)
        {
            list = new List<string>();
            pendingEarned[id] = list;
        }
        list.Add($"{Colors.COLOR_YELLOW}{name}|r");

        if (earnedTimers[id] != null) return; // a message is already counting down; this award joins it.
        var t = timer.Create();
        earnedTimers[id] = t;
        t.Start(EARNED_BATCH_SECONDS, false, () =>
        {
            earnedTimers[id] = null;
            t.Dispose();
            FlushEarnedMessage(player);
        });
    }

    private static void FlushEarnedMessage(player player)
    {
        var list = pendingEarned[player.Id];
        if (list == null || list.Count == 0) return;

        var who = Colors.PlayerNameColored(player);
        if (list.Count == 1)
        {
            Utility.TimedTextToAllPlayers(5.0f, $"{who} has earned {list[0]}.");
        }
        else if (list.Count <= EARNED_INLINE_MAX)
        {
            var names = list[0];
            for (int i = 1; i < list.Count; i++)
                names += (i == list.Count - 1 ? " and " : ", ") + list[i];
            Utility.TimedTextToAllPlayers(5.0f, $"{who} has earned {names}.");
        }
        else
        {
            var names = list[0];
            for (int i = 1; i < list.Count; i++)
                names += ", " + list[i];
            Utility.TimedTextToAllPlayers(5.0f, $"{who} has earned {list.Count} rewards!");
            Utility.TimedTextToAllPlayers(5.0f, names);
        }
        list.Clear();
    }

    /// <summary>
    /// Gives reward to all players, set Prompt to false if you don't want to show the earned prompt.
    /// </summary>
    /// <param name="award"></param>
    public static void GiveRewardAll(string award, bool earnedPrompt = true)
    {
        var color = Colors.COLOR_YELLOW_ORANGE;
        var rewardColor = Colors.COLOR_YELLOW;
        var anyoneNew = false;
        foreach (var player in Globals.ALL_PLAYERS)
        {
            if (GiveReward(player, award, false)) anyoneNew = true;
        }
        if (earnedPrompt && anyoneNew)
            Utility.TimedTextToAllPlayers(5.0f, $"{color}Congratulations! Everyone has earned|r {rewardColor}{Utility.FormatAwardName(award)}.|r");
    }

    /// <summary>
    /// Removes a previously granted award from the player, zeroing its save data, disabling the ability, and removing it from ObtainedAwards.
    /// </summary>
    /// <param name="player">The Player</param>
    /// <param name="award">The exact award name to remove.</param>
    public static void RemoveReward(player player, string award)
    {
        var kitty = Globals.ALL_KITTIES[player];
        var saveData = kitty.SaveData;
        var reward = RewardsManager.Rewards.Find(x => x.SystemRewardName() == award);

        if (reward == null)
        {
            Console.WriteLine($"RemoveReward: Reward '{award}' not found.");
            return;
        }

        RewardHelper.UpdateNestedProperty(saveData.GameAwardsSorted, reward.TypeSorted, award, 0);
        DisableAbility(player, award);
        kitty.CurrentStats.ObtainedAwards.Remove(award);
    }

    private static void EnableAbility(player player, string award)
    {
        var reward = RewardsManager.Rewards.Find(x => x.SystemRewardName() == award.ToString());
        var kitty = Globals.ALL_KITTIES[player].Unit;
        if (reward is null) return;
        kitty.DisableAbility(reward.GetAbilityID(), false, false);
    }

    private static void DisableAbility(player player, string award)
    {
        var reward = RewardsManager.Rewards.Find(x => x.SystemRewardName() == award);
        var kitty = Globals.ALL_KITTIES[player].Unit;
        if (reward is null) return;
        kitty.DisableAbility(reward.GetAbilityID(), true, false);
    }

    public static bool ReceivedAwardAlready(player player, string award)
    {
        return Globals.ALL_KITTIES[player].CurrentStats.ObtainedAwards.Contains(award);
    }

    /// <summary>
    /// Registers all gamestats for each player to earn rewards.
    /// Ex. If less than 200 saves, itll add every game stat to check periodically. to see if you've hit or gone over said value.
    /// </summary>
    public static void RegisterGamestatEvents()
    {
        try
        {
            GameStatsData gamestatsx;
            var gameStatsToIgnore = new List<string>
            {
                nameof(gamestatsx.NormalGames),
                nameof(gamestatsx.HardGames),
                nameof(gamestatsx.ImpossibleGames),
                nameof(gamestatsx.NormalWins),
                nameof(gamestatsx.HardWins),
                nameof(gamestatsx.ImpossibleWins),
                nameof(gamestatsx.NitrosObtained),
            };

            if (Gamemode.CurrentGameMode != GameMode.Standard) return;
            foreach (var player in Globals.ALL_PLAYERS)
            {
                if (player.Controller != mapcontrol.User) continue; // no bots, reduce triggers;
                if (player.SlotState != playerslotstate.Playing) continue; // no obs, no leavers.

                if (!Globals.ALL_KITTIES.TryGetValue(player, out var kittyProfile))
                {
                    var saveData = SaveManager.SaveData[player.Id];
                    if (saveData == null)
                    {
                        Logger.Critical($"Save data wasn't finished loading / found. Defaulting SaveData for {player}.");
                        Globals.ALL_KITTIES[player].SaveData = new KittyData();
                        continue;
                    }
                    Globals.ALL_KITTIES[player].SaveData = saveData;
                    kittyProfile = Globals.ALL_KITTIES[player];
                }

                if (kittyProfile.SaveData == null)
                {
                    kittyProfile.SaveData = new KittyData();
                }

                var gameStats = kittyProfile.SaveData.GameStats;

                foreach (var gameStatReward in RewardsManager.GameStatRewards)
                {
                    var gamestat = gameStatReward.GameStat;
                    if (gameStatsToIgnore.Contains(gamestat)) continue;
                    HandleGameStatTrigger(player, kittyProfile.SaveData, gamestat, gameStatReward.GameStatValue, gameStatReward.Name);
                }
            }
            AwardTrigger.RegisterTimerEvent(1.0f, true);
        }
        catch (Exception ex)
        {
            Logger.Critical($"Error in AwardManager.RegisterGamestatEvents: {ex.Message}");
        }
    }

    private static void HandleGameStatTrigger(player player, KittyData kittyStats, string gamestat, int requiredValue, string award)
    {
        var property = kittyStats.GameStats.GetType().GetProperty(gamestat);
        var value = (int)property.GetValue(kittyStats.GameStats);
        if (value < requiredValue)
        {
            triggeraction abc = null;
            abc = TriggerAddAction(AwardTrigger, () =>
            {
                if ((int)property.GetValue(kittyStats.GameStats) < requiredValue) return;
                GiveReward(player, award);
                AwardTrigger.RemoveAction(abc);
            });
        }
    }

    public static void AwardGameStatRewards()
    {
        if (Gamemode.CurrentGameMode != GameMode.Standard) return;
        foreach (var player in Globals.ALL_PLAYERS)
        {
            if (player.Controller != mapcontrol.User) continue; // no bots, reduce triggers
            if (player.SlotState != playerslotstate.Playing) continue; // no obs, no leavers

            var kittyStats = Globals.ALL_KITTIES[player].SaveData;
            var gameStats = kittyStats.GameStats;

            var normalGames = gameStats.NormalGames;
            var hardGames = gameStats.HardGames;
            var impossibleGames = gameStats.ImpossibleGames;

            var normalWins = gameStats.NormalWins;
            var hardWins = gameStats.HardWins;
            var impossibleWins = gameStats.ImpossibleWins;

            var normalPlusGames = normalGames + hardGames + impossibleGames;
            var normalPlusWins = normalWins + hardWins + impossibleWins;

            var hardPlusGames = hardGames + impossibleGames;
            var hardPlusWins = hardWins + impossibleWins;

            var impossiblePlusGames = impossibleGames;
            var impossiblePlusWins = impossibleWins;

            foreach (var gameStatReward in RewardsManager.GameStatRewards)
            {
                if (gameStatReward.GameStat != nameof(gameStats.NormalGames) && gameStatReward.GameStat != nameof(gameStats.HardGames) && gameStatReward.GameStat != nameof(gameStats.ImpossibleGames) &&
                    gameStatReward.GameStat != nameof(gameStats.NormalWins) && gameStatReward.GameStat != nameof(gameStats.HardWins) && gameStatReward.GameStat != nameof(gameStats.ImpossibleWins)) continue;

                var gameStat = gameStatReward.GameStat;
                var requiredValue = gameStatReward.GameStatValue;

                var typeProperty = kittyStats.GameAwardsSorted.GetType().GetProperty(gameStatReward.TypeSorted);
                var nestedProperty = typeProperty.PropertyType.GetProperty(gameStatReward.Name);
                var value = (int)nestedProperty.GetValue(typeProperty.GetValue(kittyStats.GameAwardsSorted));

                if (value == 1) continue;

                if (gameStat == nameof(gameStats.NormalGames) && normalPlusGames >= requiredValue) GiveReward(player, gameStatReward.Name);
                else if (gameStat == nameof(gameStats.HardGames) && hardPlusGames >= requiredValue) GiveReward(player, gameStatReward.Name);
                else if (gameStat == nameof(gameStats.ImpossibleGames) && impossiblePlusGames >= requiredValue) GiveReward(player, gameStatReward.Name);
                else if (gameStat == nameof(gameStats.NormalWins) && normalPlusWins >= requiredValue) GiveReward(player, gameStatReward.Name);
                else if (gameStat == nameof(gameStats.HardWins) && hardPlusWins >= requiredValue) GiveReward(player, gameStatReward.Name);
                else if (gameStat == nameof(gameStats.ImpossibleWins) && impossiblePlusWins >= requiredValue) GiveReward(player, gameStatReward.Name);
            }
        }
    }

    /// <summary>
    /// Applies all previously selected awards onto the player. Based on their save data.
    /// </summary>
    /// <param name="kitty"></param>
    public static void SetPlayerSelectedData(Kitty kitty)
    {
        if (kitty.Player.Controller != mapcontrol.User) return; // just reduce load, dont include bots.
        if (kitty.Player.SlotState != playerslotstate.Playing) return;
        if (Gamemode.CurrentGameMode != GameMode.Standard) return; // only apply awards in standard mode (not in tournament modes).
        var selectedData = kitty.SaveData.SelectedData; // GameSelectData class object
        Colors.SetColorJoinedAs(kitty.Player);

        ProcessAward(kitty, selectedData.SelectedSkin); // skin first, as before
        ProcessAward(kitty, selectedData.SelectedWings);
        ProcessAward(kitty, selectedData.SelectedAura);
        ProcessAward(kitty, selectedData.SelectedWindwalk);
        ProcessAward(kitty, selectedData.SelectedHat);
        ProcessAward(kitty, selectedData.SelectedTrail);
    }

    private static void ProcessAward(Kitty kitty, string selectedAwardName)
    {
        var reward = RewardsManager.Rewards.Find(x => x.Name == selectedAwardName);
        if (reward is null) return;
        reward.ApplyReward(kitty.Player, false);
    }
}
