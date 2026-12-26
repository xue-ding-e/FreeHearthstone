using System;
using System.Collections.Generic;

// Player-facing wording for puzzle goals and verdicts. Pure, so the catalog, the native overlay and the tests share one
// description of what a puzzle asks.
internal static class PuzzleText
{
    internal static bool Chinese(string locale) =>
        !string.IsNullOrEmpty(locale) && locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase);

    internal static string Goal(PuzzleGoal goal) => Goal(goal, false);

    internal static string Goal(PuzzleGoal goal, bool chinese)
    {
        if (goal == null) return "";
        switch (goal.Type) {
            case "lethal":
                if (goal.Turns <= 1)
                    return chinese ? "在本回合对敌方英雄造成致命伤害。" : "Deal lethal damage to the enemy hero this turn.";
                return chinese ? "在 " + goal.Turns + " 个回合内击败敌方英雄。" : "Defeat the enemy hero within " + goal.Turns + " turn(s).";
            case "clear":
                return chinese ? "消灭双方战场上的所有随从。" : "Destroy every minion on both boards.";
            case "mirror":
                return chinese
                    ? "让双方战场完全一致：随从、顺序、生命值、攻击力、圣盾、嘲讽和冻结状态都相同。"
                    : "Make both boards identical: the same minions in the same order with the same Health, Attack, Divine Shield, Taunt and Frozen state.";
            case "survive": {
                string turns = goal.Turns.ToString();
                string health = goal.MinHealth.ToString();
                if (chinese)
                    return "撑过 " + turns + " 个回合（双方分别计数），至少保留 " + health + " 点生命值" + (goal.IncludeArmor ? "（含护甲）" : "") + "。";
                return "Survive " + turns + " turn(s) and keep at least " + health + " Health" + (goal.IncludeArmor ? " including Armor" : "") + ".";
            }
            case "position": {
                var parts = new List<string>();
                if (goal.MinHealth > 1)
                    parts.Add(chinese ? "至少 " + goal.MinHealth + " 点生命值" + (goal.IncludeArmor ? "（含护甲）" : "") : "at least " + goal.MinHealth + " Health" + (goal.IncludeArmor ? " including Armor" : ""));
                if (goal.EnemyHealthAtMost.HasValue)
                    parts.Add(chinese ? "敌方英雄至多 " + goal.EnemyHealthAtMost.Value + " 点生命值" : "enemy hero at most " + goal.EnemyHealthAtMost.Value + " Health");
                if (goal.FriendlyMinions.HasValue)
                    parts.Add(chinese ? "我方恰好 " + goal.FriendlyMinions.Value + " 个随从" : "exactly " + goal.FriendlyMinions.Value + " friendly minion(s)");
                if (goal.EnemyMinions.HasValue)
                    parts.Add(chinese ? "敌方恰好 " + goal.EnemyMinions.Value + " 个随从" : "exactly " + goal.EnemyMinions.Value + " enemy minion(s)");
                if (goal.HandCount.HasValue)
                    parts.Add(chinese ? "手牌恰好 " + goal.HandCount.Value + " 张" : "exactly " + goal.HandCount.Value + " card(s) in hand");
                string body = string.Join(chinese ? "；" : "; ", parts.ToArray());
                return chinese ? "达成指定局面：" + body + "。" : "Reach the target position: " + body + ".";
            }
            default:
                return goal.Type ?? "";
        }
    }

    internal static string Reason(string reason, bool chinese)
    {
        switch (reason) {
            case "game_over":
                return chinese ? "对局已结束，但未达成目标。" : "The game ended before the goal was met.";
            case "turn_limit":
                return chinese ? "已达到回合上限。" : "The turn limit was reached.";
            case "step_limit":
                return chinese ? "已达到操作上限。" : "The action limit was reached.";
            case "opponent_limit":
                return chinese ? "对手的自动行动超出上限。" : "The opponent's automatic turn exceeded its limit.";
            default:
                return chinese ? "未达成目标。" : "The goal was not met.";
        }
    }

    internal static string Status(string status, bool chinese)
    {
        if (status == "solved") return chinese ? "解谜成功！" : "Solved!";
        if (status == "failed") return chinese ? "挑战失败" : "Failed";
        return chinese ? "进行中" : "In progress";
    }
}
