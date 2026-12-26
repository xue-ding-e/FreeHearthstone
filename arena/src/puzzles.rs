use crate::art::*;
use crate::model::{Modal, State, arr, flag, num, send, txt};
use rune::{
    El, ScrollSpec, TextEdit, TextStyle, col, row,
    rune_json::{Value, parse_owned},
    text_input,
};

pub struct Workshop {
    pub data: Value,
    pub pending: bool,
    error: String,
    side: i64,
    first: i64,
    hp: TextEdit,
    mana: TextEdit,
    card: TextEdit,
    zone: usize,
}
impl Default for Workshop {
    fn default() -> Self {
        Self {
            data: Value::Null,
            pending: false,
            error: String::new(),
            side: 1,
            first: 1,
            hp: TextEdit::new("30"),
            mana: TextEdit::new("10"),
            card: TextEdit::new(""),
            zone: 0,
        }
    }
}
pub fn event(s: &mut State, topic: &str, body: &str) {
    let p = &mut s.puzzles;
    match topic {
        "puzzle-busy" => p.pending = body == "1",
        "puzzle-error" => {
            p.error = body.to_string();
            p.pending = false;
        }
        "puzzle-view" => match parse_owned(body) {
            Ok(data) => {
                p.data = data;
                p.error.clear();
                p.pending = false;
            }
            _ => p.error = "题目读取失败，请重新打开。".into(),
        },
        _ => {}
    }
}
fn ask(s: &mut State, args: &str) {
    if !s.puzzles.pending {
        s.puzzles.pending = true;
        send(&format!("puzzle\t{args}"));
    }
}
fn action(label: &str, event: &'static str, primary: bool) -> El {
    key(label, &format!("puzzle-{event}"), primary, move |s| {
        ask(s, event)
    })
    .h(36.)
    .px(13.)
}
fn field<'a>(v: &'a Value, k: &str) -> &'a Value {
    static NONE: Value = Value::Null;
    v.get(k).unwrap_or(&NONE)
}
fn goal(v: &str) -> &'static str {
    match v {
        "lethal" => "斩杀",
        "mirror" => "镜像",
        "clear" => "清场",
        "survive" => "生存",
        "position" => "达成目标",
        _ => "自定义",
    }
}
fn task(g: &Value) -> String {
    let mut label = match txt(g, "type") {
        "lethal" => "击败对方英雄".into(),
        "mirror" => "使双方随从的排列、身材和状态相同".into(),
        "clear" => "清空双方场上的随从".into(),
        "survive" => format!("双方回合分别计数，保留至少 {} 点生命{}", num(g, "min_health"),
            if crate::model::flag(g,"include_armor") { "（含护甲）" } else { "" }),
        _ => {
            let mut parts = Vec::new();
            for (name, desc) in [
                ("hand_count", "手牌数"),
                ("friendly_minions", "己方随从数"),
                ("enemy_minions", "对方随从数"),
                ("enemy_health_at_most", "对方生命最多"),
            ] {
                if g.get(name).is_some() {
                    parts.push(format!("{desc} {}", num(g, name)));
                }
            }
            if num(g, "min_health") > 1 {
                parts.push(format!("己方生命至少 {}", num(g, "min_health")));
            }
            parts.join("，")
        }
    };
    if flag(g, "include_armor") {
        label.push_str("（含护甲）");
    }
    format!("{} 回合内 · {label}", num(g, "turns"))
}
fn unit(c: &Value) -> String {
    let label = txt(c, "name");
    if num(c, "max_health") > 0 {
        format!(
            "{label}  {}/{}{}{}",
            num(c, "attack"),
            num(c, "health"),
            if flag(c, "taunt") { " 嘲讽" } else { "" },
            if flag(c, "divine_shield") {
                " 圣盾"
            } else {
                ""
            }
        )
    } else {
        label.to_string()
    }
}
fn describe(player: &Value, id: i64) -> String {
    if id == 0 {
        return String::new();
    }
    for (side, name) in [("own", "我方"), ("opponent", "敌方")] {
        let v = field(player, side);
        if num(field(v, "hero"), "entity_id") == id {
            return format!("{name}英雄");
        }
        if num(field(v, "power"), "entity_id") == id {
            return "英雄技能".into();
        }
        for (i, c) in arr(v, "board").iter().enumerate() {
            if num(c, "entity_id") == id {
                return format!("{}{} · {}", name, i + 1, txt(c, "name"));
            }
        }
    }
    for zone in ["hand", "choices"] {
        for (i, c) in arr(player, zone).iter().enumerate() {
            if num(c, "entity_id") == id {
                return format!("{} · {}", i + 1, txt(c, "name"));
            }
        }
    }
    format!("实体 {id}")
}
fn option(player: &Value, o: &Value) -> String {
    let kind = txt(o, "kind");
    let mut name = match kind {
        "play_card" => "打出",
        "attack" => "攻击",
        "hero_power" => "使用",
        "choose" => "选择",
        "end_turn" => "结束回合",
        "trade" => "交易",
        "prepare" => "准备",
        "forge" => "锻造",
        "activate_location" => "使用地标",
        "activate_old_god" => "激活",
        _ => kind,
    }
    .to_string();
    let source = describe(player, num(o, "source_entity_id"));
    if !source.is_empty() {
        name.push_str(&format!("  {source}"));
    }
    let target = describe(player, num(o, "target_entity_id"));
    if !target.is_empty() {
        name.push_str(&format!("  →  {target}"));
    }
    let branch = num(o, "choice_entity_id");
    if kind == "choose" && branch > 0 {
        let pick = arr(player, "choices")
            .iter()
            .find(|card| num(card, "entity_id") == branch);
        name.push_str(
            &pick
                .map(|v| format!(" · {}", txt(v, "name")))
                .unwrap_or_else(|| format!("  选项 {branch}")),
        );
    } else if branch >= 0 && kind == "play_card" {
        name.push_str(&format!("  分支 {}", branch + 1));
    }
    if num(o, "position") > 0 {
        name.push_str(&format!("  位置 {}", num(o, "position") + 1));
    }
    name
}
fn side(v: &Value, me: bool) -> El {
    let hero = field(v, "hero");
    let board = arr(v, "board")
        .iter()
        .enumerate()
        .map(|(n, c)| format!("{} · {}", n + 1, unit(c)))
        .collect::<Vec<_>>()
        .join("      ");
    let mut box_ = col()
        .w_full()
        .gap(8.)
        .padding(14.)
        .radius(8.)
        .border(1., c(LINE))
        .gradient(
            c(if me { 0x1c3848 } else { 0x55261a }),
            c(if me { 0x19222b } else { 0x351912 }),
        )
        .child(
            bar()
                .w_full()
                .gap(10.)
                .child(t(
                    if me { "我方" } else { "敌方" },
                    15.,
                    720.,
                    if me { 0x91d8ff } else { 0xffb293 },
                ))
                .child(t(txt(hero, "name"), 15., 600., INK).grow(1.).min_w(0.))
                .child(t(
                    format!(
                        "生命 {}    护甲 {}    法力 {}/{}",
                        num(hero, "health"),
                        num(hero, "armor"),
                        num(v, "mana"),
                        num(v, "max_mana")
                    ),
                    14.,
                    670.,
                    GOLD,
                )),
        )
        .child(paragraph(
            if board.is_empty() {
                "场上暂无随从"
            } else {
                &board
            },
            14.,
            INK,
        ));
    let weapon = field(v, "weapon");
    if !txt(weapon, "name").is_empty() {
        box_ = box_.child(t(
            format!(
                "武器  {}   {}/{}",
                txt(weapon, "name"),
                num(weapon, "attack"),
                num(weapon, "health")
            ),
            14.,
            600.,
            INK,
        ));
    }
    box_.child(muted(format!(
        "手牌 {}     牌堆 {}     奥秘区 {}",
        num(v, "hand_count"),
        num(v, "deck_count"),
        num(v, "secret_count")
    )))
}
fn choose(s: &mut State, seat: i64) {
    let p = &mut s.puzzles;
    let start = field(&p.data, "start");
    p.side = seat;
    p.hp = TextEdit::new(num(start, if seat == 1 { "hp1" } else { "hp2" }).to_string());
    p.mana = TextEdit::new(num(start, if seat == 1 { "mana1" } else { "mana2" }).to_string());
}
pub fn page(s: &State, w: f32, h: f32) -> El {
    let p = &s.puzzles;
    let v = field(&p.data, "view");
    let g = field(v, "goal");
    let player = field(v, "player");
    let rev = num(&p.data, "revision");
    let row_h = h - 102.;
    let left = if w < 1200. { 208. } else { 234. };
    let right = (w * 0.282).clamp(304., 435.);
    let head = bar()
        .w_full()
        .h(42.)
        .gap(9.)
        .child(crate::ui::section("谜题工坊", ""))
        .child(fill())
        .child(action("粘贴分享码", "paste", false))
        .child(action("导入文件", "file", false))
        .child(action("复制分享码", "copy", false))
        .child(action("导出 JSON", "export", false))
        .child(
            key("编辑副本", "edit-puzzle", false, |s| {
                choose(s, 1);
                s.puzzles.first = num(field(&s.puzzles.data, "start"), "first");
                s.modal = Modal::PuzzleEdit;
            })
            .h(36.)
            .px(14.),
        );
    let mut picker = panel()
        .size(left, row_h)
        .padding(13.)
        .gap(8.)
        .child(t("本机题库", 17., 710., GOLD))
        .child(rule());
    let mut list = col()
        .w_full()
        .grow(1.)
        .min_h(0.)
        .gap(5.)
        .scroll(ScrollSpec::default());
    for (n, item) in arr(&p.data, "items").iter().enumerate() {
        let name = txt(item, "key").to_string();
        let selected = txt(item, "title") == txt(v, "title");
        list = list.child(
            active(
                col()
                    .key(format!("puzzle-row-{n}"))
                    .label(txt(item, "title").to_string())
                    .w_full()
                    .h(57.)
                    .px(10.)
                    .py(7.)
                    .gap(3.)
                    .radius(6.)
                    .fill(c(if selected { 0x73431f } else { 0x311b12 })),
            )
            .child(t(
                format!("{:02}   {}", n + 1, txt(item, "title")),
                14.,
                660.,
                if selected { GOLD } else { INK },
            ))
            .child(muted(goal(txt(item, "goal"))))
            .on_press(move |s: &mut State| ask(s, &format!("open\t{name}"))),
        );
    }
    let list = crate::scroll::attach(list);
    picker = picker.child(list).child(action("重新读取", "list", false));
    if rev != 0 {
        picker = picker.child(
            key("在游戏中挑战", "puzzle-game", true, move |s| {
                if s.busy || s.puzzles.pending {
                    s.notice("请等待当前操作完成");
                } else if !s.installed {
                    s.jump(crate::model::Page::Tools);
                    s.notice("请先准备独立游戏副本，再回到工坊开始挑战");
                } else if s.settings.kind != "offline" {
                    if s.live {
                        s.notice("联机中可在游戏主页按 F12 打开题库。发送编辑副本请切换到离线模式。");
                    } else {
                        crate::settings::open_mode(s, "offline");
                    }
                } else {
                    ask(s, &format!("game\t{rev}"));
                }
            })
            .w_full()
            .h(40.),
        );
    }
    let mut center = panel()
        .size(w - left - right - 78., row_h)
        .padding(16.)
        .gap(11.);
    let mut acts = panel().size(right, row_h).padding(14.).gap(10.);
    if rev != 0 {
        let status = txt(v, "status");
        let complete = status != "playing";
        center = center
            .child(
                bar()
                    .gap(12.)
                    .w_full()
                    .child(t(txt(v, "title"), 20., 740., GOLD).grow(1.).min_w(0.))
                    .child(muted(goal(txt(g, "type")))),
            )
            .child(paragraph(task(g), 14., INK));
        let mut scene = col()
            .w_full()
            .grow(1.)
            .min_h(0.)
            .gap(9.)
            .scroll(ScrollSpec::default())
            .child(side(field(player, "opponent"), false))
            .child(side(field(player, "own"), true));
        let cards = arr(player, "hand")
            .iter()
            .enumerate()
            .map(|(i, c)| format!("{} · {}（{}）", i + 1, txt(c, "name"), num(c, "cost")))
            .collect::<Vec<_>>();
        scene = scene.child(t("我的手牌", 15., 680., GOLD)).child(paragraph(
            if cards.is_empty() {
                "手牌为空".into()
            } else {
                cards.join("   ")
            },
            15.,
            INK,
        ));
        if !arr(player, "secrets").is_empty() {
            scene = scene.child(paragraph(
                format!(
                    "我的奥秘  {}",
                    arr(player, "secrets")
                        .iter()
                        .map(|c| txt(c, "name"))
                        .collect::<Vec<_>>()
                        .join("、")
                ),
                14.,
                INK,
            ));
        }
        for (who, caption) in [("own_quest", "我方任务"), ("opposing_quest", "敌方任务")] {
            if let Some(q) = v.get(who) {
                scene = scene.child(muted(format!(
                    "{caption}  {}  ·  进度 {}",
                    txt(q, "card"),
                    num(q, "progress")
                )));
            }
        }
        let scene = crate::scroll::attach(scene);
        center = center.child(scene).child(
            bar()
                .gap(10.)
                .w_full()
                .child(muted(format!(
                    "第 {} 回合 · {} / {} 步",
                    num(v, "turn"),
                    num(v, "steps"),
                    num(v, "limit")
                )))
                .child(fill())
                .child(action("撤销", "undo", false))
                .child(action("重来", "reset", false)),
        );
        acts = acts
            .child(t(
                if p.pending {
                    "结算中…"
                } else if status == "solved" {
                    "解题成功"
                } else if complete {
                    "未能达成目标"
                } else {
                    "选择行动"
                },
                18.,
                720.,
                GOLD,
            ))
            .child(rule());
        let mut moves = col()
            .key(format!("legal-{rev}"))
            .grow(1.)
            .w_full()
            .min_h(0.)
            .gap(8.)
            .scroll(ScrollSpec::default());
        if complete {
            moves = moves.child(paragraph(
                if status == "solved" {
                    "已达成本题目标。可以撤销一步，或换一道题继续。"
                } else {
                    "尝试其他出牌顺序，注意回合和法力限制。"
                },
                15.,
                INK,
            ));
        }
        for (i, opt) in arr(v, "options").iter().enumerate() {
            let description = option(player, opt);
            moves = moves.child(
                active(
                    col()
                        .key(format!("action-{i}"))
                        .label(description.clone())
                        .w_full()
                        .padding(12.)
                        .min_h(43.)
                        .fill(c(0x51311f))
                        .border(1., c(0x895434))
                        .radius(7.),
                )
                .child(paragraph(
                    description,
                    14.,
                    if txt(opt, "kind") == "end_turn" {
                        GOLD
                    } else {
                        INK
                    },
                ))
                .on_press(move |s: &mut State| ask(s, &format!("move\t{rev}\t{i}"))),
            );
        }
        let moves = crate::scroll::attach(moves);
        acts = acts.child(moves);
    } else {
        center = center.child(muted(if p.pending {
            "正在准备离线规则…"
        } else {
            "选择左侧题目或导入分享码。"
        }));
    }
    if !p.error.is_empty() {
        acts = acts.child(paragraph(&p.error, 13., RED));
    }
    col().size(w, h).px(24.).py(20.).gap(14.).child(head).child(
        row()
            .gap(15.)
            .w_full()
            .child(picker)
            .child(center)
            .child(acts),
    )
}
fn input(s: &State, n: i32, w: f32) -> El {
    let p = &s.puzzles;
    text_input(
        match n {
            0 => &p.hp,
            1 => &p.mana,
            _ => &p.card,
        },
        TextStyle::new(15., 500.),
    )
    .key(format!("edit-field-{n}"))
    .single_line()
    .placeholder(
        if n == 2 {
            "卡牌 ID，如 CS2_120"
        } else {
            "数值"
        },
        c(MUTED),
    )
    .on_edit(move |s: &mut State| match n {
        0 => &mut s.puzzles.hp,
        1 => &mut s.puzzles.mana,
        _ => &mut s.puzzles.card,
    })
    .w(w)
    .h(40.)
    .px(10.)
    .py(8.)
    .radius(6.)
    .border(1., c(LINE))
    .fill(c(0x21140f))
    .color(c(INK))
}
pub fn edit(body: El, s: &State) -> El {
    let p = &s.puzzles;
    let mut zone = bar().gap(9.);
    for (i, label) in ["手牌", "牌堆底部", "场上"].iter().enumerate() {
        zone = zone.child(tab(label, &format!("zone-{i}"), p.zone == i, move |s| {
            s.puzzles.zone = i
        }));
    }
    body.child(muted(
        "每次修改会重开当前题目。复制分享码或导出文件即可保存。",
    ))
    .child(
        bar()
            .gap(9.)
            .child(tab("玩家一", "edit-one", p.side == 1, |s| choose(s, 1)))
            .child(tab("玩家二", "edit-two", p.side == 2, |s| choose(s, 2)))
            .child(key(
                if p.first == 1 {
                    "先手 · 玩家一"
                } else {
                    "先手 · 玩家二"
                },
                "edit-first",
                false,
                |s| s.puzzles.first = 3 - s.puzzles.first,
            )),
    )
    .child(
        bar()
            .gap(11.)
            .child(muted("生命"))
            .child(input(s, 0, 78.))
            .child(muted("法力"))
            .child(input(s, 1, 72.))
            .child(key("应用数值", "edit-apply", true, |s| {
                let p = &s.puzzles;
                let (Ok(h), Ok(m)) = (p.hp.text.parse::<u16>(), p.mana.text.parse::<u16>()) else {
                    return;
                };
                let cmd = format!("edit\t{}\t{h}\t{m}\t{}", p.side, p.first);
                s.modal = Modal::None;
                ask(s, &cmd);
            })),
    )
    .child(rule())
    .child(zone)
    .child(bar().gap(10.).child(input(s, 2, 288.)).child(key(
        "增加一张",
        "edit-add",
        true,
        |s| {
            let card = s.puzzles.card.text.trim();
            if card.is_empty()
                || !card.bytes().all(|c| c.is_ascii_alphanumeric() || c == b'_')
                || card.len() > 64
            {
                return;
            }
            let cmd = format!(
                "add\t{}\t{card}\t{}",
                ["hand", "deck", "board"][s.puzzles.zone],
                s.puzzles.side
            );
            s.modal = Modal::None;
            ask(s, &cmd);
        },
    )))
    .child(paragraph(
        "修改奥秘、任务、胜利条件和随机落点等更多设置时，请导出 JSON，按指引编辑后重新导入。",
        14.,
        MUTED,
    ))
}
