//! The organizer's hot-seat draft has a separate local channel and cannot address a match.
//! Online decisions always carry the event, board, step and revision that were displayed.
use crate::art::*;
use crate::model::{Page, State, arr, flag, mode_name, num, reason_text, send, txt};
use rune::{
    El, ScrollSpec, TextEdit, TextStyle, Tx, col, row,
    rune_json::{Value, parse_owned},
    text_input,
};
use std::time::{Duration, Instant};

const HOME: u32 = 0x9dd8f0;
const AWAY: u32 = 0xffb09a;
const LOCAL: usize = 1;
const WATCH: usize = 2;

#[derive(Default)]
struct View {
    data: Option<Value>,
    received: Option<Instant>,
    selected: Vec<(String, String)>,
    filter: TextEdit,
    side: i64,
    detail: String,
}
pub struct Studio {
    tab: usize,
    online: View,
    desk: View,
    watch: Value,
    wild: bool,
    pub isolated: bool,
    seconds: usize,
    quantity: usize,
    replace: bool,
    busy: bool,
    error: String,
    next: Option<Instant>,
    playing: bool,
    follow: bool,
    speed: usize,
    requested: Option<Instant>,
    jump: TextEdit,
}
impl Default for Studio {
    fn default() -> Self {
        Self {
            tab: 0,
            online: View::default(),
            desk: View::default(),
            watch: Value::Null,
            wild: false,
            isolated: false,
            seconds: 2,
            quantity: 1,
            replace: true,
            busy: false,
            error: String::new(),
            next: None,
            playing: false,
            follow: false,
            speed: 1,
            requested: None,
            jump: TextEdit::new(""),
        }
    }
}
fn field<'a>(v: &'a Value, k: &str) -> &'a Value {
    static NULL: Value = Value::Null;
    v.get(k).unwrap_or(&NULL)
}
fn strings(v: &Value, k: &str) -> String {
    arr(v, k)
        .iter()
        .filter_map(Value::as_str)
        .collect::<Vec<_>>()
        .join("、")
}
fn subject(x: &str) -> &'static str {
    match x {
        "Hero" => "职业",
        "Pack" => "扩展包",
        "Card" => "卡牌",
        "Deck" => "套牌",
        _ => "阵容",
    }
}
fn verb(x: &str) -> &'static str {
    if x == "Ban" { "禁用" } else { "选用" }
}
fn stage(x: &str) -> &'static str {
    match x {
        "forming" => "组队",
        "draft" => "禁选",
        "confirm" => "确认开局",
        "build" => "构筑",
        "playing" => "对局中",
        "complete" => "已结束",
        "forfeit" => "超时判负",
        "void" => "本轮作废",
        "break" => "局间休息",
        _ => "赛事大厅",
    }
}
fn team(n: i64) -> &'static str {
    if n == 1 { "主队" } else { "客队" }
}
fn role(x: &str) -> &'static str {
    match x {
        "self" => "本人视角",
        "teammate" => "队友视角",
        "ob" => "OB 双方视角",
        _ => "公开视角",
    }
}
fn value(view: &View) -> &Value {
    static NONE: Value = Value::Null;
    view.data.as_ref().unwrap_or(&NONE)
}
fn stamp(v: &Value) -> (&str, &str, i64, i64, i64, bool) {
    (
        txt(field(v, "room"), "id"),
        txt(v, "stage"),
        num(v, "round"),
        num(field(v, "panel"), "step"),
        num(v, "side"),
        flag(v, "ready"),
    )
}
impl Studio {
    fn view(&self) -> &View {
        if self.tab == LOCAL {
            &self.desk
        } else {
            &self.online
        }
    }
    fn view_mut(&mut self) -> &mut View {
        if self.tab == LOCAL {
            &mut self.desk
        } else {
            &mut self.online
        }
    }
    pub fn searching(&self) -> bool {
        let d = value(self.view());
        self.tab != WATCH && txt(d, "stage") == "draft" && flag(field(d, "panel"), "may_submit")
    }
    pub fn search(&mut self) {
        self.filter(0)
    }
    pub fn referee_only(&mut self) {
        self.tab = LOCAL;
        self.isolated = true;
    }
    pub fn online_tab(&mut self) {
        self.tab = 0;
    }
    pub fn enrolled(&self) -> bool {
        matches!(
            txt(value(&self.online), "stage"),
            "forming" | "draft" | "build" | "confirm" | "playing" | "break"
        )
    }
    pub fn offline(&mut self) {
        self.online = View::default();
        self.watch = Value::Null;
        self.playing = false;
        self.follow = false;
        self.requested = None;
    }
    fn ask(&mut self, cmd: &str) {
        if cmd.starts_with("referee\t") {
            if self.busy {
                return;
            }
            self.busy = true;
        }
        self.error.clear();
        self.requested = Some(Instant::now());
        send(cmd);
    }
    fn filter(&mut self, page: i64) {
        let local = self.tab == LOCAL;
        let v = self.view();
        let side = num(value(v), "side");
        let q = v
            .filter
            .text
            .trim()
            .chars()
            .filter(|c| !c.is_control())
            .take(60)
            .collect::<String>();
        self.ask(&if local {
            format!("referee\tview\t{side}\t{page}\t{q}")
        } else {
            format!("event\tfilter\t{page}\t{q}")
        });
    }
    fn step(&mut self, action: &str) {
        let view = self.view();
        let d = value(view);
        let room = field(d, "room");
        let id = txt(room, "id");
        let step = field(d, "panel")
            .get("step")
            .and_then(Value::as_i64)
            .unwrap_or(-1);
        let keys = view
            .selected
            .iter()
            .map(|c| c.0.as_str())
            .collect::<Vec<_>>()
            .join(",");
        let cmd = if self.tab == LOCAL {
            if action == "move" {
                format!("referee\tmove\t{id}\t{}\t{step}\t{keys}", num(d, "side"))
            } else {
                format!("referee\t{action}")
            }
        } else {
            format!(
                "event\t{action}\t{id}\t{}\t{step}\t{}\t{keys}",
                num(d, "round"),
                num(room, "revision")
            )
        };
        self.ask(&cmd);
    }
    fn seek(&mut self, index: i64, delta: i64, manual: bool) {
        let id = txt(field(&self.watch, "current"), "match");
        if id.is_empty() {
            return;
        }
        if manual {
            self.playing = false;
            self.follow = index < 0;
        }
        self.ask(&format!("watch\t{id}\t{index}\t{delta}"));
    }
    fn open(&mut self, id: &str, live: bool) {
        self.tab = WATCH;
        self.watch = Value::Null;
        self.playing = false;
        self.follow = live;
        self.ask(&format!("watch\t{id}\t{}\t0", if live { -1 } else { 0 }));
    }
}
pub fn receive(s: &mut State, topic: &str, body: &str) {
    let e = &mut s.events;
    match topic {
        "referee-busy" => {
            e.busy = body == "1";
            if !e.busy {
                e.requested = None;
            }
            return;
        }
        "event-error" | "referee-error" => {
            e.error = body.to_owned();
            e.requested = None;
            e.playing = false;
            e.follow = false;
            if topic == "referee-error" {
                e.busy = false;
            }
            if body.contains("视角不可用") || body.contains("未展示回放") {
                e.watch = Value::Null;
            }
            return;
        }
        _ => {}
    }
    e.requested = None;
    let Ok(data) = parse_owned(body) else {
        e.error = "赛事数据无法读取，请刷新。".into();
        return;
    };
    if topic == "watch-view" {
        e.watch = data;
        if !flag(field(&e.watch,"current"),"live"){e.follow=false;}
        e.next = None;
        return;
    }
    let v = if topic == "referee-view" {
        &mut e.desk
    } else {
        &mut e.online
    };
    if stamp(value(v)) != stamp(&data) {
        v.selected.clear();
        v.detail.clear();
        v.filter = TextEdit::new("");
    }
    v.side = num(&data, "side");
    v.received = Some(Instant::now());
    v.data = Some(data);
}
pub fn refresh(s: &mut State) {
    let e = &mut s.events;
    e.error.clear();
    e.next = None;
    e.playing = false;
    e.follow = false;
    if e.tab == LOCAL {
        if e.desk.data.is_some() {
            e.filter(num(field(value(&e.desk), "panel"), "page"));
        }
    } else if s.live
        && flag(&s.desk, "online")
        && !matches!(
            txt(&s.desk, "stage"),
            "ready" | "playing" | "waiting" | "finished"
        )
    {
        e.ask(if e.tab == WATCH {
            "watch\tlist"
        } else {
            "event\tview"
        });
    }
}
fn switch(s: &mut State, tab: usize) {
    s.events.tab = tab;
    if tab == WATCH {
        s.events.watch = Value::Null;
    }
    refresh(s);
}
pub fn poll(s: &mut State, tx: &mut Tx) -> bool {
    let online = s.online() && !s.in_game();
    let e = &mut s.events;
    let now = Instant::now();
    let d = value(e.view());
    if e.tab == LOCAL
        && (d.get("room").is_none() || flag(d, "paused") || txt(d, "stage") != "draft")
    {
        return false;
    }
    if e.tab != LOCAL && !online {
        return false;
    }
    let mut ms = if e.tab == WATCH && e.playing {
        [1700, 850, 425, 215][e.speed]
    } else {
        1100
    };
    if e.tab == WATCH && !e.playing && !e.follow {
        return false;
    }
    if txt(d, "stage") == "list" {
        ms = 3000;
    }
    let page = num(field(d, "panel"), "page");
    let finished = matches!(txt(d, "stage"), "complete" | "void" | "forfeit");
    let due = e.next.get_or_insert(now + Duration::from_millis(ms));
    if *due > now {
        tx.wake_after(due.saturating_duration_since(now));
        return false;
    }
    e.next = Some(now + Duration::from_millis(ms));
    tx.wake_after(Duration::from_millis(ms));
    if e.busy
        || e.requested
            .is_some_and(|at| at.elapsed() < Duration::from_secs(6))
    {
        return false;
    }
    if e.tab == WATCH {
        if e.follow {
            e.seek(-1, 0, false);
        } else {
            let i = num(field(&e.watch, "frame"), "index") + 1;
            if i >= num(&e.watch, "count") {
                e.playing = false;
            } else {
                e.seek(i, 0, false);
            }
        }
    } else if e.tab == LOCAL {
        e.filter(page);
    } else if !finished {
        e.ask("event\tview");
    }
    true
}

fn list(key: &str) -> El {
    col()
        .key(key.to_owned())
        .w_full()
        .min_h(0.)
        .grow(1.)
        .gap(8.)
        .scroll(ScrollSpec::default())
}
fn btn(label: &str, id: &str, accent: bool, f: impl Fn(&mut Studio) + 'static) -> El {
    key(label, id, accent, move |s| f(&mut s.events))
        .px(12.)
        .h(35.)
}
fn step(label: &str, action: &'static str, accent: bool) -> El {
    btn(label, &format!("event-{action}"), accent, move |e| {
        e.step(action)
    })
}
fn chip(label: &str, ink: u32) -> El {
    bar()
        .px(9.)
        .h(26.)
        .radius(6.)
        .fill(c(ink).alpha(0.13))
        .child(t(label, 13., 660., ink))
}
fn title(label: &str) -> El {
    t(label, 18., 740., GOLD)
}
fn disconnected(s: &State, w: f32, h: f32) -> El {
    let mid = if s.in_game() {
        "本局正在进行"
    } else {
        "联机赛事需要在线身份"
    };
    let line = if s.in_game() {
        "本局结算并返回大厅后，可查看下一桌或观战队友。"
    } else {
        "从对战页接入服务器，使用同一身份报名或观看。线下裁判台可独立使用。"
    };
    panel()
        .size(w, h)
        .center()
        .gap(18.)
        .child(title(mid))
        .child(muted(line))
        .child(
            bar()
                .gap(12.)
                .child(key("前往对战", "event-play", true, |s| {
                    s.jump(Page::Play)
                }))
                .child(key("打开线下裁判台", "event-local", false, |s| {
                    switch(s, LOCAL)
                })),
        )
}
fn start(s: &State, w: f32, h: f32) -> El {
    let e = &s.events;
    let local = e.tab == LOCAL;
    let v = value(e.view());
    let width = (w * 0.41).min(490.);
    let mut left = panel()
        .size(width, h)
        .padding(20.)
        .gap(15.)
        .child(title(if local {
            "新建线下禁选"
        } else {
            "发起系列赛"
        }));
    let mut right = panel().size(w - width - 14., h).padding(20.).gap(13.);
    if local {
        left = left.child(
            bar()
                .gap(8.)
                .child(tab("标准", "desk-standard", !e.wild, |s: &mut State| {
                    s.events.wild = false
                }))
                .child(tab("狂野", "desk-wild", e.wild, |s: &mut State| {
                    s.events.wild = true
                })),
        );
        const TIMES: [i32; 7] = [0, 15, 30, 40, 45, 60, 90];
        let time = TIMES[e.seconds];
        let clock = if time == 0 {
            "不限时".to_string()
        } else {
            format!("每步 {time} 秒")
        };
        left = left
            .gap(11.)
            .child(
                bar()
                    .gap(7.)
                    .child(
                        btn(&clock, "desk-seconds", false, |e| {
                            e.seconds = (e.seconds + 1) % TIMES.len()
                        })
                        .px(9.),
                    )
                    .child(
                        btn(
                            &format!("数量 ×{}", e.quantity),
                            "desk-count",
                            false,
                            |e| e.quantity = e.quantity % 4 + 1,
                        )
                        .px(9.),
                    )
                    .child(
                        btn(
                            if e.replace {
                                "冲突补足"
                            } else {
                                "重复合并"
                            },
                            "desk-duplicates",
                            false,
                            |e| e.replace = !e.replace,
                        )
                        .px(9.),
                    ),
            )
            .child(paragraph(
                "点击切换时限和每方数量。数量用于卡牌禁选及系统随机阶段。",
                13.,
                MUTED,
            ));
        for (id, label) in [
            ("twin", "双桌 · 职业与卡牌"),
            ("random", "系统随机禁用与强制选用"),
            ("packs", "随机包 · 同时禁选"),
            ("format", "载入赛制 JSON"),
            ("load", "恢复裁判记录"),
        ] {
            left = left.child(
                btn(label, &format!("desk-{id}"), id == "twin", move |e| {
                    let mode = if e.wild {
                        "wild_casual"
                    } else {
                        "standard_casual"
                    };
                    e.ask(&match id {
                        "load" => "referee\tload".into(),
                        "format" => format!("referee\tformat\t{mode}"),
                        _ => format!(
                            "referee\tnew\t{mode}\t{id}\t{}\t{}\t{}",
                            TIMES[e.seconds],
                            e.quantity,
                            if e.replace { "replace" } else { "consume" }
                        ),
                    });
                })
                .w_full(),
            );
        }
        right = right.child(title("裁判操作")).child(rule());
        for (n, head, line) in [
            (
                "1",
                "同屏交接",
                "先选本次操作方。双方同时禁选时，第一份选择会封存，等另一方提交后揭示。",
            ),
            (
                "2",
                "控时与纠错",
                "可以暂停倒计时、撤销和重做。撤销后计时暂停，裁判确认后再恢复。",
            ),
            (
                "3",
                "保存现场",
                "保存文件包含双方决定与随机种子。由裁判保管，可在同版本恢复。",
            ),
        ] {
            right = right
                .child(
                    bar()
                        .gap(10.)
                        .child(sigil(n, 28.))
                        .child(t(head, 16., 680., INK)),
                )
                .child(paragraph(line, 14., MUTED));
        }
    } else {
        left = left.child(muted(format!(
            "{}  ·  {}",
            mode_name(txt(&s.desk, "mode")),
            if txt(&s.desk, "policy_title").is_empty() {
                "默认规则"
            } else {
                txt(&s.desk, "policy_title")
            }
        )));
        for (id, label, note) in [
            (
                "twin",
                "2v2  双桌交换",
                "四人、两桌同步开局。常规八局，平分追加完整八局。",
            ),
            (
                "duel",
                "1v1  双局交换",
                "两人各交一套，交换先后手和套牌，两局同分记平。",
            ),
            (
                "custom",
                arr(v, "formats")
                    .get(2)
                    .and_then(Value::as_str)
                    .unwrap_or(""),
                "本服发布的自定义赛制，入席后查看规则。",
            ),
        ] {
            if label.is_empty() {
                continue;
            }
            left = left
                .child(
                    btn(label, &format!("create-{id}"), id == "twin", move |e| {
                        e.ask(&format!("event\tcreate\t{id}"))
                    })
                    .w_full(),
                )
                .child(paragraph(note, 14., MUTED));
        }
        left = left.child(rule()).child(paragraph(
            "队长负责 BP 与阵容提交，队员可登记个人构筑。默认天梯赛按整组计一次系列分，独立于单局天梯。",
            13.,
            GOLD,
        ));
        let mut l = list("event-room-list");
        for room in arr(v, "rooms") {
            let seats = arr(room, "seats");
            let mut line = col()
                .gap(9.)
                .w_full()
                .padding(12.)
                .radius(7.)
                .fill(c(BG).alpha(0.65))
                .child(t(
                    format!(
                        "{}  ·  {}",
                        txt(room, "title"),
                        mode_name(txt(room, "mode"))
                    ),
                    16.,
                    670.,
                    INK,
                ))
                .child(muted(format!(
                    "{}  ·  {} 局  ·  版本 {}",
                    txt(room, "profile"),
                    num(room, "regulation"),
                    num(room, "revision")
                )));
            for (side, slots) in seats.chunks((seats.len() / 2).max(1)).enumerate() {
                let mut teamrow = bar().gap(9.).child(chip(
                    team(side as i64 + 1),
                    if side == 0 { HOME } else { AWAY },
                ));
                for (i, name) in slots.iter().enumerate() {
                    let n = side * slots.len() + i + 1;
                    let id = txt(room, "id").to_string();
                    let name = name.as_str().unwrap_or("");
                    teamrow = teamrow.child(if name.is_empty() {
                        btn(
                            if i == 0 {
                                "加入队长席"
                            } else {
                                "加入队员席"
                            },
                            &format!("slot-{id}-{n}"),
                            false,
                            move |e| e.ask(&format!("event\tjoin\t{id}\t{n}")),
                        )
                    } else {
                        t(name, 14., 600., INK).max_w(128.)
                    });
                }
                line = line.child(teamrow);
            }
            l = l.child(line);
        }
        if arr(v, "rooms").is_empty() {
            l = l.child(muted("暂无空席。创建赛事后，队友和对手可在这里加入。"));
        }
        if !arr(v, "history").is_empty() {
            l = l.child(rule()).child(title("我的系列战绩"));
            for row in arr(v, "history") {
                let result = match num(row, "winner") {
                    1 => "主队胜",
                    2 => "客队胜",
                    _ => "平局",
                };
                l = l.child(paragraph(
                    format!(
                        "{}   {}  ·  {}  {} 比 {}  {}   ·   {result}{}",
                        crate::model::when(num(row, "finished") / 1000),
                        txt(row, "title"),
                        txt(row, "home"),
                        num(row, "home_units") as f64 / 2.,
                        num(row, "away_units") as f64 / 2.,
                        txt(row, "away"),
                        if txt(row, "stage") == "forfeit" {
                            "（判负）"
                        } else {
                            ""
                        }
                    ),
                    14.,
                    INK,
                ));
            }
        }
        if !arr(v, "standings").is_empty() {
            l = l.child(rule()).child(title("系列天梯  ·  Glicko-2"));
            for x in arr(v, "standings") {
                l = l.child(paragraph(
                    format!(
                        "{}  {}  #{}    {}   ·   {} 分    {} 胜 {} 平 {} 负",
                        mode_name(txt(x, "mode")),
                        if txt(x, "format") == "twin" {
                            "2v2"
                        } else {
                            "1v1"
                        },
                        num(x, "rank"),
                        txt(x, "team"),
                        num(x, "rating"),
                        num(x, "wins"),
                        num(x, "ties"),
                        num(x, "losses")
                    ),
                    14.,
                    if flag(x, "self") { GOLD } else { INK },
                ));
            }
        }
        right = right
            .child(title("开放席位"))
            .child(crate::scroll::attach(l));
    }
    row().size(w, h).gap(14.).child(left).child(right)
}

fn draft(s: &State, w: f32, h: f32) -> El {
    let e = &s.events;
    let v = e.view();
    let local = e.tab == LOCAL;
    let d = value(v);
    let room = field(d, "room");
    let phase = txt(d, "stage");
    let p = field(d, "panel");
    let side = num(d, "side");
    let rail = if w < 1160. { 248. } else { 300. };
    let mid = w - rail - 14.;
    let mut info = panel()
        .size(rail, h)
        .padding(15.)
        .gap(11.)
        .child(title(txt(room, "title")))
        .child(muted(format!(
            "{}  ·  修订 {}",
            mode_name(txt(room, "mode")),
            num(room, "revision")
        )));
    let mut history = list("event-log");
    if !local {
        let seats = arr(room, "seats");
        for (k, group) in seats.chunks((seats.len() / 2).max(1)).enumerate() {
            let score = num(d, if k == 0 { "home" } else { "away" }) as f64 / 2.;
            history = history.child(
                bar()
                    .gap(6.)
                    .child(chip(team(k as i64 + 1), if k == 0 { HOME } else { AWAY }))
                    .child(fill())
                    .child(t(format!("{score} 分"), 16., 750., GOLD)),
            );
            for (i, person) in group.iter().enumerate() {
                let mine = (k * group.len() + i + 1) as i64 == num(d, "slot");
                let player = person
                    .as_str()
                    .filter(|x| !x.is_empty())
                    .unwrap_or("等待入席");
                history = history.child(
                    t(
                        format!(
                            "{}   {player}{}",
                            if i == 0 { "队长" } else { "队员" },
                            if mine { "  · 我" } else { "" }
                        ),
                        14.,
                        560.,
                        if mine { GOLD } else { INK },
                    )
                    .max_w(rail - 50.),
                );
            }
        }
        history = history
            .child(muted(format!(
                "已赛 {} / {} 局 · 加时 {} 组",
                num(d, "games"),
                num(room, "regulation"),
                num(d, "extra")
            )))
            .child(rule());
    }
    history = history.child(t("禁选记录", 15., 680., INK));
    if arr(p, "results").is_empty() {
        history = history.child(muted("双方锁定后公布结果"));
    }
    for r in arr(p, "results").iter().rev() {
        history = history.child(t(
            format!(
                "{:02}  {}{}",
                num(r, "step") + 1,
                verb(txt(r, "intent")),
                subject(txt(r, "subject"))
            ),
            14.,
            650.,
            GOLD,
        ));
        for (k, n, ink) in [
            ("one", "主", HOME),
            ("two", "客", AWAY),
            ("extra", "补", GOLD),
        ] {
            let values = strings(r, k);
            let auto = flag(r, if k == "one" { "auto_one" } else { "auto_two" }) && k != "extra";
            if !values.is_empty() || auto {
                history = history.child(paragraph(
                    format!(
                        "{n}  {}{}",
                        if auto { "自动 · " } else { "" },
                        if values.is_empty() { "跳过" } else { &values }
                    ),
                    13.,
                    ink,
                ));
            }
        }
    }
    history = history.child(rule()).child(t("阶段顺序", 14., 660., GOLD));
    for r in arr(d, "schedule") {
        history = history.child(paragraph(r.as_str().unwrap_or(""), 13., MUTED));
    }
    info = info.child(crate::scroll::attach(history));
    let mut body = panel().size(mid, h).padding(16.).gap(12.);
    let mut head = bar().w_full().gap(10.).child(chip(stage(phase), GOLD));
    let is_draft = phase == "draft";
    if is_draft {
        head = head.child(title(&format!(
            "第 {} 步  ·  {}{}",
            num(p, "step") + 1,
            verb(txt(p, "intent")),
            subject(txt(p, "subject"))
        )));
    } else {
        head = head.child(title(txt(room, "profile")));
    }
    head = head.child(fill());
    if let Some(ms) = d.get("remaining_ms").and_then(Value::as_i64) {
        let elapsed = if flag(d, "paused") {
            0
        } else {
            v.received.map_or(0, |now| now.elapsed().as_millis() as i64)
        };
        let sec = ((ms - elapsed).max(0) + 999) / 1000;
        head = head.child(t(
            format!(
                "{}{:02}:{:02}",
                if flag(d, "paused") { "暂停  " } else { "" },
                sec / 60,
                sec % 60
            ),
            23.,
            780.,
            if sec < 10 { RED } else { GOLD },
        ));
    } else if is_draft || phase == "build" {
        head = head.child(muted("不限时"));
    }
    body = body.child(head).child(rule());
    let mut actions = bar().w_full().gap(8.);
    let can_build = phase == "build" && flag(d, "captain") && !flag(d, "ready");
    if is_draft && flag(p, "may_submit") || can_build {
        let limit = if can_build {
            num(d, "decks")
        } else {
            num(p, "count")
        } as usize;
        let picking = if can_build {
            arr(d, "pool")
        } else {
            arr(p, "choices")
        };
        let mut options = bar().w_full().gap(9.);
        if local && txt(p, "actors") == "Simultaneous" {
            for n in 1..=2 {
                options = options.child(tab(
                    team(n),
                    &format!("desk-team-{n}"),
                    side == n,
                    move |s: &mut State| {
                        s.events.ask(&format!("referee\tview\t{n}\t0\t"));
                    },
                ));
            }
        } else {
            options = options.child(chip(team(side), if side == 1 { HOME } else { AWAY }));
        }
        if is_draft {
            let collision = match txt(p, "collision") {
                "Replace" => "冲突补足",
                "Shared" => "允许共享",
                _ => "重复合并",
            };
            options = options.child(muted(if txt(p, "actors") == "Simultaneous" {
                collision
            } else {
                "依次选择"
            }));
            let search = text_input(&v.filter, TextStyle::new(14., 500.))
                .key("bp-search")
                .label("禁选候选搜索")
                .single_line()
                .placeholder("名称、编号、职业、费2、7+", c(MUTED))
                .on_edit(|s: &mut State| &mut s.events.view_mut().filter)
                .min_w(110.)
                .grow(1.)
                .h(35.)
                .px(10.)
                .py(6.)
                .radius(6.)
                .border(1., c(LINE))
                .fill(c(BG))
                .color(c(INK));
            options = options
                .child(search)
                .child(btn("搜索", "bp-find", false, |e| e.filter(0)))
                .child(btn("清空", "bp-clear", false, |e| {
                    e.view_mut().filter = TextEdit::new("");
                    e.filter(0);
                }));
        } else {
            options = options
                .child(muted("预设或完整个人构筑"))
                .child(fill())
                .child(step("登记已选个人套牌", "add", false));
        }
        body = body.child(options);
        let page = num(p, "page");
        let total = num(p, "total");
        let mut grid = list(&format!("bp-{}-{page}-{}", num(p, "step"), phase));
        let cols = if can_build {
            2
        } else if mid > 910. {
            4
        } else {
            3
        };
        let cell = (mid - 56. - (cols - 1) as f32 * 8.) / cols as f32;
        for group in picking.chunks(cols) {
            let mut line = row().w_full().gap(8.);
            for item in group {
                let k = txt(item, "key").to_string();
                let label = txt(item, "label").to_string();
                let marked = v.selected.iter().any(|(id, _)| *id == k);
                let cost = num(item, "cost");
                let card = txt(p,"subject")=="Card" && !can_build && !txt(item, "card").is_empty();
                let more = if card {
                    format!(
                        "{label}   ·   {k}   ·   DBF {}   {}",
                        num(item, "dbf"),
                        txt(item, "text")
                    )
                } else {
                    label.clone()
                };
                let mut tile = active(
                    bar()
                        .key(format!("choice-{k}"))
                        .label(label.clone())
                        .size(cell, if card { 67. } else { 51. })
                        .px(9.)
                        .gap(8.)
                        .gradient(
                            c(if marked { 0x835128 } else { 0x54311d }),
                            c(if marked { 0x563114 } else { 0x321c12 }),
                        )
                        .radius(7.)
                        .border(
                            if marked { 2. } else { 1. },
                            c(if marked { GOLD } else { LINE }),
                        ),
                );
                if card {
                    tile = tile.child(chip(&format!("{cost}费"),HOME));
                } else if txt(p, "subject") == "Hero" && !can_build {
                    tile = tile.child(chip("职业",GOLD));
                }
                let max = cell
                    - if card || (txt(p, "subject") == "Hero" && !can_build) {
                        74.
                    } else {
                        37.
                    };
                let mut copy = col()
                    .gap(4.)
                    .child(t(&label, 14., 680., if marked { GOLD } else { INK }).max_w(max));
                if card {
                    copy = copy.child(
                        muted(format!("{}  ·  {}", txt(item, "class"), txt(item, "set")))
                            .max_w(max),
                    );
                }
                tile = tile.child(copy).child(fill());
                if marked {
                    tile = tile.child(t("✓", 15., 780., GOLD));
                }
                line = line.child(tile.on_press(move |s: &mut State| {
                    let v = s.events.view_mut();
                    v.detail = more.clone();
                    if let Some(i) = v.selected.iter().position(|(id, _)| *id == k) {
                        v.selected.remove(i);
                    } else {
                        if limit == 1 {
                            v.selected.clear();
                        }
                        if v.selected.len() < limit {
                            v.selected.push((k.clone(), label.clone()));
                        }
                    }
                }));
            }
            grid = grid.child(line);
        }
        if picking.is_empty() {
            grid = grid.child(muted("没有匹配的候选。清空搜索或更换筛选条件。"));
        }
        body = body.child(crate::scroll::attach(grid));
        if !v.detail.is_empty() {
            body = body.child(muted(&v.detail).max_w(mid - 40.));
        }
        let names = v
            .selected
            .iter()
            .map(|(_, n)| n.as_str())
            .collect::<Vec<_>>()
            .join("、");
        actions = actions
            .child(
                t(
                    format!("已选 {}/{}  {}", v.selected.len(), limit, names),
                    14.,
                    640.,
                    GOLD,
                )
                .max_w(mid - 450.),
            )
            .child(fill());
        if is_draft && total > 24 {
            if page > 0 {
                actions = actions.child(btn("上一页", "bp-prev", false, move |e| {
                    e.filter(page - 1)
                }));
            }
            actions = actions.child(muted(format!("{} / {}", page + 1, (total + 23) / 24)));
            if (page + 1) * 24 < total {
                actions = actions.child(btn("下一页", "bp-next", false, move |e| {
                    e.filter(page + 1)
                }));
            }
        }
        if v.selected.len() == limit {
            actions = actions.child(step(
                if can_build {
                    "提交阵容"
                } else {
                    "确认锁定"
                },
                if can_build { "build" } else { "move" },
                true,
            ));
        }
    } else {
        let mut text = list("bp-info");
        let ready = flag(d, "ready");
        let (hero, line) = match phase {
            "forming" => (
                "确认席位与赛制",
                "全员入席后逐人确认。每队首席负责禁选与构筑，选手共用两队提交的套牌。",
            ),
            "draft" | "build" if ready => {
                ("本队已锁定", "等待对方操作。对方的选择在本步骤结束前保密。")
            }
            "draft" | "build" => ("等待当前操作方", "由轮到的一方队长完成选择。"),
            "confirm" => (
                "确认参战",
                "确认后开局。双方将分别使用本轮选出的两套构筑，并按赛制轮换。",
            ),
            "break" => (
                "本轮已结算",
                "准备后等待其他选手。完整轮换后按赛制重新禁选、构筑或结算。",
            ),
            "playing" => (
                "另一桌仍在对局",
                "本桌已经结束。可从队友一侧观战，比分将在两桌完成后更新。",
            ),
            _ if local => ("禁选结束", "可撤销上一步，或保存裁判记录。"),
            _ => (
                match num(d, "winner") {
                    1 => "主队获胜",
                    2 => "客队获胜",
                    _ if phase == "void" => "比赛作废",
                    _ => "平局",
                },
                "本场赛事已结束。",
            ),
        };
        text = text
            .child(t(hero, 23., 730., INK))
            .child(paragraph(line, 15., MUTED));
        if !strings(d, "lineup").is_empty() {
            text = text.child(paragraph(
                format!("本队阵容  ·  {}", strings(d, "lineup")),
                15.,
                GOLD,
            ));
        }
        if phase == "forming" {
            let tie = if num(room, "overtime") > 0 {
                format!("平分后每次加赛 {} 局", num(room, "overtime"))
            } else {
                "平分记平".into()
            };
            text = text
                .child(paragraph(
                    format!(
                        "{}  ·  常规 {} 局  ·  {tie}",
                        mode_name(txt(room, "mode")),
                        num(room, "regulation")
                    ),
                    15.,
                    GOLD,
                ))
                .child(paragraph(
                    "比赛开放延时公开观战。经授权的 OB 可看双方手牌，先结束的选手只能看队友一侧。",
                    14.,
                    MUTED,
                ));
            text = text.child(paragraph(
                if flag(room, "ranked") {
                    "本场计入系列天梯，队伍按参赛成员识别。"
                } else {
                    "本场只记系列战绩。"
                },
                14.,
                GOLD,
            ));
            actions = actions.child(step(
                if num(d, "slot") == 1 {
                    "取消组队"
                } else {
                    "离开组队"
                },
                "leave",
                false,
            ));
            if !ready
                && arr(room, "seats")
                    .iter()
                    .all(|row| row.as_str().is_some_and(|x| !x.is_empty()))
            {
                actions = actions.child(step("确认参赛", "ready", true));
            }
        } else if phase == "build" && !ready {
            actions = actions.child(step("登记已选个人套牌", "add", true));
            text = text.child(muted("可从牌库选用个人套牌并登记给队长，锁定由队长完成。"));
            for deck in arr(d, "pool")
                .iter()
                .filter(|item| txt(item, "key").starts_with("personal-"))
            {
                text = text.child(muted(txt(deck, "label")));
            }
        } else if phase == "confirm" && !ready {
            actions = actions.child(step("确认开局", "confirm", true));
        } else if phase == "break" && !ready {
            actions = actions.child(step("准备下一桌", "next", true));
        } else if !txt(d, "watch").is_empty() {
            let id = txt(d, "watch").to_string();
            actions = actions.child(btn("观战队友", "watch-team", true, move |e| {
                e.open(&id, true)
            }));
        } else if matches!(phase, "complete" | "void" | "forfeit") && !local {
            actions = actions.child(step("返回大厅", "dismiss", true));
        } else if ready {
            actions = actions.child(muted("已确认，等待其他选手"));
        }
        body = body.child(crate::scroll::attach(text));
    }
    body = body.child(actions);
    if local {
        let mut tools = bar().w_full().gap(7.);
        if is_draft {
            tools = tools.child(if flag(d, "paused") {
                step("继续计时", "resume", true)
            } else {
                step("暂停", "pause", false)
            });
        }
        if flag(d, "undo") {
            tools = tools.child(step("撤销", "undo", false));
        }
        if flag(d, "redo") {
            tools = tools.child(step("重做", "redo", false));
        }
        body = body.child(rule()).child(
            tools
                .child(step("回到开头", "reset", false))
                .child(fill())
                .child(step("保存记录", "save", false))
                .child(btn("其他赛制", "desk-back", false, |e| {
                    if !e.busy {
                        send("referee\tdetach");
                        e.desk = View::default();
                        e.requested = None;
                    }
                })),
        );
    }
    row().size(w, h).gap(14.).child(body).child(info)
}

fn side_view(v: &Value, ink: u32, active: bool, w: f32) -> El {
    let public = field(v, "public");
    let hero = field(public, "hero");
    let mut header = bar()
        .w_full()
        .gap(9.)
        .child(chip(if ink==HOME{"一席"}else{"二席"},ink))
        .child(t(txt(public, "display_name"), 16., 700., ink).max_w(w * 0.22));
    if active {
        header = header.child(chip("行动中", ink));
    }
    header = header.child(fill()).child(t(
        format!(
            "生命 {}  护甲 {}   ·   法力 {}/{}",
            num(hero, "health"),
            num(hero, "armor"),
            num(public, "mana"),
            num(public, "max_mana")
        ),
        14.,
        650.,
        INK,
    ));
    let mut side = col()
        .w_full()
        .padding(14.)
        .gap(10.)
        .radius(8.)
        .border(1., c(ink).alpha(0.45))
        .fill(c(ink).alpha(0.065))
        .child(header);
    let mut stats = format!(
        "{}   ·   牌库 {}   手牌 {}   奥秘 {}",
        txt(hero, "name"),
        num(public, "deck_count"),
        num(public, "hand_count"),
        num(public, "secret_count")
    );
    if let Some(weapon) = public.get("weapon") {
        stats.push_str(&format!(
            "   ·   武器 {}  {}/{}",
            txt(weapon, "name"),
            num(weapon, "attack"),
            num(weapon, "health")
        ));
    }
    side = side.child(paragraph(stats, 13., MUTED));
    if arr(public, "board").is_empty() {
        side = side.child(muted("场上没有随从"));
    }
    for group in arr(public, "board").chunks(4) {
        let mut l = bar().w_full().gap(7.);
        for card in group {
            let mut traits = String::new();
            for (key, name) in [
                ("taunt", " 嘲讽"),
                ("divine_shield", " 圣盾"),
                ("exhausted", " 已行动"),
            ] {
                if flag(card, key) {
                    traits.push_str(name);
                }
            }
            l = l.child(
                col()
                    .w((w - 81.) / 4.)
                    .gap(5.)
                    .padding(8.)
                    .radius(6.)
                    .fill(c(BG).alpha(0.75))
                    .child(t(txt(card, "name"), 14., 630., INK).max_w((w - 81.) / 4. - 16.))
                    .child(muted(format!(
                        "{} / {}{}",
                        num(card, "attack"),
                        num(card, "health"),
                        traits
                    ))),
            );
        }
        side = side.child(l);
    }
    for (zone, name) in [("hand", "手牌"), ("secrets", "奥秘"), ("choices", "待选")] {
        if v.get(zone).is_none() {
            continue;
        }
        let cards = arr(v, zone)
            .iter()
            .map(|card| format!("[{}] {}", num(card, "cost"), txt(card, "name")))
            .collect::<Vec<_>>();
        if !cards.is_empty() {
            side = side.child(paragraph(
                format!("{name}   {}", cards.join("    ")),
                14.,
                ink,
            ));
        }
    }
    side
}
fn watch(s: &State, w: f32, h: f32) -> El {
    let e = &s.events;
    let d = &e.watch;
    let f = field(d, "frame");
    let meta = field(d, "current");
    if d.get("frame").is_none() {
        let mut rows = list("watch-list");
        for item in arr(d, "items") {
            let id = txt(item, "match").to_owned();
            let live = flag(item, "live");
            let delay = num(item, "delay");
            let mut subtitle = format!(
                "{}  ·  {}",
                mode_name(txt(item, "mode")),
                crate::model::when(num(item, "started") / 1000)
            );
            if num(item, "table") > 0 {
                subtitle.push_str(&format!(
                    "  ·  第 {} 轮 {} 桌",
                    num(item, "board"),
                    num(item, "table")
                ));
            }
            if delay > 0 {
                subtitle.push_str(&format!("  ·  延时 {delay} 秒"));
            }
            rows = rows.child(
                bar()
                    .w_full()
                    .h(80.)
                    .px(15.)
                    .gap(14.)
                    .radius(8.)
                    .fill(c(BG).alpha(0.62))
                    .child(chip(
                        if live { "直播" } else { "回放" },
                        if live { HOME } else { GOLD },
                    ))
                    .child(
                        col()
                            .gap(6.)
                            .child(
                                t(
                                    format!("{}   对   {}", txt(item, "left"), txt(item, "right")),
                                    17.,
                                    680.,
                                    INK,
                                )
                                .max_w(w - 415.),
                            )
                            .child(muted(subtitle)),
                    )
                    .child(fill())
                    .child(chip(role(txt(item, "role")), MUTED))
                    .child(btn(
                        if live { "进入观战" } else { "开始回放" },
                        &format!("watch-{id}"),
                        true,
                        move |e| e.open(&id, live),
                    )),
            );
        }
        if arr(d, "items").is_empty() {
            rows = rows.child(muted(
                "暂无可观看的对局。赛事转播有延时，个人回放在结算后提供。",
            ));
        }
        return panel()
            .size(w, h)
            .padding(20.)
            .gap(14.)
            .child(title("可观看的对局"))
            .child(rule())
            .child(crate::scroll::attach(rows));
    }
    let i = num(f, "index");
    let count = num(d, "count");
    let live = flag(meta, "live");
    let delay = num(meta, "delay");
    let rail = if w > 1150. { 298. } else { 248. };
    let available = w - rail - 14.;
    let mut head = bar()
        .w_full()
        .gap(10.)
        .child(btn("返回列表", "watch-back", false, |e| {
            e.follow = false;
            e.playing = false;
            e.watch = Value::Null;
            e.ask("watch\tlist");
        }))
        .child(chip(role(txt(meta, "role")), GOLD));
    if delay > 0 {
        head = head.child(muted(format!("延时 {delay} 秒")));
    }
    head = head.child(fill()).child(
        t(
            if txt(f, "phase") == "finished" {
                format!(
                    "{}  ·  {}",
                    reason_text(txt(f, "reason")),
                    match num(f, "winner") {
                        1 => format!("{} 胜", txt(meta, "left")),
                        2 => format!("{} 胜", txt(meta, "right")),
                        _ => "平局".into(),
                    }
                )
            } else {
                format!("第 {} 回合", num(f, "turn"))
            },
            16.,
            680.,
            INK,
        )
        .max_w(available * 0.4),
    );
    let mut board = list("watch-position");
    let swap = field(field(f, "two"), "hand").as_array().is_some()
        && field(field(f, "one"), "hand").as_array().is_none();
    for n in if swap { [1, 2] } else { [2, 1] } {
        board = board.child(side_view(
            field(f, if n == 1 { "one" } else { "two" }),
            if n == 1 { HOME } else { AWAY },
            num(f, "active") == n,
            available - 48.,
        ));
    }
    let mut controls = bar().w_full().gap(6.);
    for (id, label, index, delta) in [
        ("begin", "开局", 0, 0),
        ("turn-back", "上回合", i, -1),
        ("back", "上一步", (i - 1).max(0), 0),
        ("forward", "下一步", (i + 1).min(count - 1), 0),
        ("turn-forward", "下回合", i, 1),
    ] {
        controls = controls.child(
            btn(label, &format!("replay-{id}"), false, move |e| {
                e.seek(index, delta, true)
            })
            .px(8.),
        );
    }
    controls = controls
        .child(btn(
            if e.playing { "暂停" } else { "播放" },
            "watch-play",
            true,
            move |e| {
                e.follow = false;
                e.playing = !e.playing;
                e.next = None;
                if e.playing && i == count - 1 {
                    e.seek(0, 0, false);
                }
            },
        ))
        .child(btn(
            ["0.5×", "1×", "2×", "4×"][e.speed],
            "watch-speed",
            false,
            |e| {
                e.speed = (e.speed + 1) % 4;
                e.next = None;
            },
        ))
        .child(fill())
        .child(btn(
            if live { "跟随直播" } else { "终局" },
            "watch-end",
            false,
            move |e| {
                e.seek(-1, 0, true);
                e.follow = live;
            },
        ));
    let progress = bar().w_full().h(6.).radius(3.).fill(c(BG)).child(
        row()
            .h(6.)
            .w((available - 32.) * (i + 1) as f32 / count.max(1) as f32)
            .radius(3.)
            .fill(c(GOLD)),
    );
    let center = panel()
        .size(available, h)
        .padding(16.)
        .gap(12.)
        .child(head)
        .child(crate::scroll::attach(board))
        .child(progress)
        .child(controls);
    let mut events = list("replay-actions");
    let detail = format!(
        "{} · {} · 规则 v{}",
        mode_name(txt(meta, "mode")),
        txt(d, "data"),
        num(d, "revision")
    );
    events = events.child(paragraph(detail, 13., MUTED));
    if flag(d, "verified") {
        events = events.child(chip("已校验完整回放", HOME));
    }
    events = events.child(rule()).child(title("本步事件"));
    if arr(f, "events").is_empty() {
        events = events.child(muted(if i == 0 {
            "开局发牌"
        } else {
            "等待双方完成换牌"
        }));
    }
    for ev in arr(f, "events") {
        let kind = match txt(ev, "kind") {
            "attack" => "攻击",
            "end_turn" => "结束回合",
            "card_play" => "出牌",
            "hero_power" => "英雄技能",
            "concede" => "认输",
            "mulligan_complete" => "换牌完成",
            "choice_complete" => "选择完成",
            "trade" => "交易",
            "forge" => "锻造",
            "location" => "使用地标",
            "damage" => "伤害",
            "heal" => "治疗",
            "death" => "死亡",
            "summon" => "召唤",
            "draw" => "抽牌",
            "game_over" => "对局结束",
            x => x,
        };
        events = events.child(paragraph(
            format!(
                "#{}   {}  {}  {}",
                num(ev, "sequence"),
                kind,
                txt(ev, "card_id"),
                if num(ev, "amount") != 0 {
                    num(ev, "amount").to_string()
                } else {
                    String::new()
                }
            ),
            14.,
            INK,
        ));
    }
    events = events.child(rule()).child(title("跳转回合"));
    for (n, mark) in arr(d, "turns").iter().enumerate() {
        let pos = mark.as_i64().unwrap_or(0);
        events = events.child(btn(
            &format!(
                "{}  ·  第 {} 步",
                if n == 0 {
                    "起手".to_owned()
                } else {
                    format!("回合 {n}")
                },
                pos + 1
            ),
            &format!("turn-{pos}"),
            pos == i,
            move |e| e.seek(pos, 0, true),
        ));
    }
    let sidebar = panel()
        .size(rail, h)
        .padding(15.)
        .gap(11.)
        .child(title(&format!("第 {} / {count} 步", i + 1)))
        .child(
            bar()
                .gap(6.)
                .child(
                    text_input(&e.jump, TextStyle::new(14., 520.))
                        .key("jump-frame")
                        .label("要跳转到的步数")
                        .single_line()
                        .placeholder("步数", c(MUTED))
                        .on_edit(|s: &mut State| &mut s.events.jump)
                        .w(90.)
                        .h(35.)
                        .px(10.)
                        .py(6.)
                        .radius(6.)
                        .border(1., c(LINE))
                        .fill(c(BG))
                        .color(c(INK)),
                )
                .child(btn("跳转", "watch-jump", false, move |e| {
                    match e.jump.text.trim().parse::<i64>() {
                        Ok(n) if n > 0 && n <= count => e.seek(n - 1, 0, true),
                        _ => e.error = format!("请输入 1 至 {count} 的步数。"),
                    }
                })),
        )
        .child(crate::scroll::attach(events));
    row().size(w, h).gap(14.).child(center).child(sidebar)
}
pub fn page(s: &State, w: f32, h: f32) -> El {
    let e = &s.events;
    let width = w - 48.;
    let mut nav = bar()
        .w_full()
        .gap(9.)
        .h(38.)
        .child(t("赛事", 22., 770., GOLD));
    for (i, name) in ["线上赛事", "线下裁判", "观战与回放"].iter().enumerate() {
        if e.isolated && i != LOCAL {
            continue;
        }
        nav = nav.child(tab(
            name,
            &format!("studio-{i}"),
            e.tab == i,
            move |s: &mut State| switch(s, i),
        ));
    }
    nav = nav.child(fill());
    if e.tab == LOCAL && e.desk.data.is_some() {
        nav=nav.child(step("游戏内 F6","game",true));
    }
    if e.tab == LOCAL {
        nav = nav.child(muted(if e.busy {
            "本机处理中…"
        } else {
            "仅限本机 · 不计分"
        }));
    }
    nav = nav.child(key("刷新", "event-refresh", false, refresh).px(13.).h(34.));
    let mut body = col().size(w, h).px(24.).py(17.).gap(12.).child(nav);
    let mut height = h - 84.;
    if !e.error.is_empty() {
        body = body.child(t(&e.error, 14., 630., RED).h(22.).max_w(width));
        height -= 34.;
    }
    body.child(if e.tab != LOCAL && (!s.online() || s.in_game()) {
        disconnected(s, width, height)
    } else if e.tab == WATCH {
        watch(s, width, height)
    } else if value(e.view()).get("room").is_some() {
        draft(s, width, height)
    } else {
        start(s, width, height)
    })
}
#[cfg(feature = "qa")]
pub fn preview_watch(s: &mut State) {
    s.events.tab = WATCH;
    receive(
        s,
        "watch-view",
        r#"{"items":[],"current":{"match":"preview","mode":"wild_casual","role":"teammate","left":"对方队长","right":"北方选手","live":true,"delay":0},"count":7,"turns":[0,2,5],"data":"测试卡池","revision":1,"frame":{"index":5,"turn":2,"phase":"main_turn","active":2,"one":{"public":{"display_name":"对方队长","hero":{"name":"HERO_01","health":29,"armor":2},"mana":1,"max_mana":2,"deck_count":26,"hand_count":4,"board":[{"name":"CS2_120","attack":2,"health":3}]}},"two":{"public":{"display_name":"北方选手","hero":{"name":"HERO_08","health":30},"mana":2,"max_mana":2,"deck_count":24,"hand_count":2,"board":[]},"hand":[{"name":"CS2_029","cost":4},{"name":"CS2_024","cost":2}]},"events":[{"sequence":4,"kind":"end_turn"}]}}"#,
    );
}
