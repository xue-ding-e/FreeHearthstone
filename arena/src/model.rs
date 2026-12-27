use rune::{
    SecretInput, TextEdit, Tx,
    rune_json::{Value, parse_owned},
};
use std::io::{self, BufRead, Write};
use std::sync::mpsc::{Receiver, sync_channel};
use std::time::{Duration, Instant};

pub const MODES: [(&str, &str); 4] = [
    ("standard_casual", "标准普通"),
    ("standard_ranked", "标准天梯"),
    ("wild_ranked", "狂野天梯"),
    ("wild_casual", "狂野普通"),
];
// Stored control indices stay stable. Group the two choices for each card pool on screen.
pub const MODE_ORDER: [usize; 4] = [0, 1, 3, 2];
pub fn is_ranked(i: usize) -> bool {
    matches!(MODES[i].0, "standard_ranked" | "wild_ranked")
}
pub fn mode_name(id: &str) -> &'static str {
    MODES.iter().find(|x| x.0 == id).map_or("好友对战", |x| x.1)
}
pub fn txt<'a>(o: &'a Value, k: &str) -> &'a str {
    o.get(k).and_then(Value::as_str).unwrap_or("")
}
pub fn num(o: &Value, k: &str) -> i64 {
    o.get(k).and_then(Value::as_i64).unwrap_or(0)
}
pub fn flag(o: &Value, k: &str) -> bool {
    o.get(k).and_then(Value::as_bool).unwrap_or(false)
}
pub fn arr<'a>(o: &'a Value, k: &str) -> &'a [Value] {
    o.get(k).and_then(Value::as_array).unwrap_or(&[])
}
pub fn rate(row: &Value) -> String {
    let n = games(row);
    if n == 0 {
        "—".into()
    } else {
        format!("{:.1}%", num(row, "wins") as f32 * 100. / n as f32)
    }
}
pub fn games(row: &Value) -> i64 {
    num(row, "wins") + num(row, "losses") + num(row, "ties")
}
pub fn result_text(n: i64) -> &'static str {
    match n {
        1 => "胜利",
        -1 => "失败",
        _ => "平局",
    }
}
pub fn reason_text(id: &str) -> &'static str {
    match id {
        "concede" => "认输结束",
        "disconnect" => "断线判定",
        "timeout" => "超时判定",
        "game_over" => "正常结束",
        _ => "对局结束",
    }
}
pub fn when(t: i64) -> String {
    // Timestamps and monthly season cutoffs use Beijing time on both sides.
    if !(0..=32_503_680_000).contains(&t) {
        return "—".into();
    }
    let local = t + 28800;
    let mut days = local / 86400;
    let leap = |year| year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);
    let mut year = 1970;
    loop {
        let span = if leap(year) { 366 } else { 365 };
        if days < span {
            break;
        }
        days -= span;
        year += 1;
    }
    let mut m = 1;
    for len in [
        31,
        if leap(year) { 29 } else { 28 },
        31,
        30,
        31,
        30,
        31,
        31,
        30,
        31,
        30,
        31,
    ] {
        if days < len {
            break;
        }
        days -= len;
        m += 1;
    }
    format!(
        "{:02}-{:02}   {:02}:{:02}",
        m,
        days + 1,
        local / 3600 % 24,
        local / 60 % 60
    )
}
/// Beijing wall-clock `HH:mm` for epoch milliseconds; used for invitation expiry hints.
pub fn clock(ms: i64) -> String {
    if ms <= 0 {
        return "—".into();
    }
    let local = ms / 1000 + 28800;
    format!(
        "{:02}:{:02}",
        (local / 3600).rem_euclid(24),
        (local / 60).rem_euclid(60)
    )
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Page {
    Home,
    Play,
    Puzzles,
    Events,
    Library,
    Data,
    Rank,
    Friends,
    Tools,
}
impl Page {
    pub const ALL: [Page; 8] = [
        Page::Home,
        Page::Play,
        Page::Library,
        Page::Puzzles,
        Page::Data,
        Page::Rank,
        Page::Friends,
        Page::Tools,
    ];
    pub fn name(self) -> &'static str {
        match self {
            Self::Home => "首页",
            Self::Play => "对战",
            Self::Library => "牌库",
            Self::Data => "数据",
            Self::Rank => "排行",
            Self::Friends => "好友",
            Self::Tools => "工具",
            Self::Puzzles => "谜题",
            Self::Events => "赛事",
        }
    }
}
#[derive(PartialEq, Debug)]
pub enum Modal {
    None,
    Update,
    Connection,
    Automation,
    Backup,
    Prepare,
    PuzzleEdit,
    Release,
    Login,
    Challenge(String, String, String, i64),
    // Accept/decline/withdraw are one-click now, so production no longer opens this legacy
    // confirmation dialog. The QA suite still uses the variant to check that a changed invitation
    // dismisses a stale confirmation; `social::answer`/`modal_command` keep it rendering.
    #[allow(dead_code)]
    Answer(String, bool),
    Help,
    Profile(i64),
    History(usize),
    RenameDeck(String),
    ArchiveDeck(String),
    DeleteDecks(Vec<String>),
    ReadProfiles,
    UseDeck(String),
}
pub struct State {
    pub puzzles: crate::puzzles::Workshop,
    pub events: crate::events::Studio,
    pub settings: crate::settings::Settings,
    pub backup: crate::backup::Backup,

    pub book: crate::library::Book,
    pub page: Page,
    pub back: Vec<Page>,
    pub forward: Vec<Page>,
    pub modal: Modal,
    pub desk: Value,
    pub summary: Value,
    pub mode: usize,
    pub source: String,
    pub installed: bool,
    pub free: i32,
    pub copy_root: String,
    pub copy_custom: bool,
    pub busy: bool,
    pub team_host:bool,
    pub percent: i32,
    pub phase: String,
    pub detail: String,
    pub can_keep_components: bool,
    pub failure: String,
    pub code: String,
    pub live: bool,
    pub ready: bool,
    pub reconnect: bool,
    pub assistant_gone: bool,
    pub who: TextEdit,
    pub ticket: SecretInput,
    pub remember_access: bool,
    pub query: TextEdit,
    pub hint: String,
    pub session_log: String,
    pub season_menu: bool,
    pub fav_only: bool,
    pub history_mode: usize,
    pub score_sort: usize,
    pub pending_login: bool,
    pub local_game: bool,
    pub battle_net: bool,
    pub chosen: String,
    pub last_info: String,
    pub notice_until: Option<Instant>,
    pub current_game_mode: usize,
    pub selected_mode: Option<usize>,
    input: Option<Receiver<String>>,
}
impl Default for State {
    fn default() -> Self {
        Self {
            book: crate::library::Book::default(),
            puzzles: Default::default(),
            events: Default::default(),
            settings: Default::default(),
            backup: Default::default(),

            page: Page::Home,
            back: vec![],
            forward: vec![],
            modal: Modal::None,
            desk: Value::Null,
            summary: Value::Null,
            mode: 1,
            source: String::new(),
            installed: false,
            free: -1,
            copy_root: String::new(),
            copy_custom: false,
            busy: false,
            team_host:false,
            percent: 0,
            phase: String::new(),
            detail: String::new(),
            can_keep_components: false,
            failure: String::new(),
            code: String::new(),
            live: false,
            ready: false,
            reconnect: false,
            assistant_gone: false,
            who: TextEdit::new(""),
            ticket: SecretInput::default(),
            remember_access: false,
            query: TextEdit::new(""),
            hint: String::new(),
            session_log: String::new(),
            season_menu: false,
            fav_only: false,
            history_mode: 0,
            score_sort: 0,
            pending_login: false,
            local_game: false,
            battle_net: false,
            chosen: String::new(),
            last_info: String::new(),
            notice_until: None,
            current_game_mode: 0,
            selected_mode: None,
            input: None,
        }
    }
}
// Keep the short-command boundary except for a complete, typed list of local deck IDs.
// One library can contain 1,000 rows. Splitting it into chunks would lose atomic deletion.
fn valid_ui_command(message: &str) -> bool {
    if message.is_empty() || message.len() > 65_020 || message.contains(['\r', '\n']) {
        return false;
    }
    let mut fields = message.split('\t');
    match fields.next() {
        Some("book-delete" | "book-export-selected") => {
            let mut count = 0;
            for id in fields {
                count += 1;
                if count > 1000 || id.len() != 64 || !id.bytes().all(|b| b.is_ascii_hexdigit()) {
                    return false;
                }
            }
            count > 0
        }
        Some("event" | "referee") => message.len() <= 8192,
        _ => message.len() <= 730,
    }
}
pub fn send(message: &str) {
    if !valid_ui_command(message) {
        return;
    }
    #[cfg(all(feature = "qa", test))]
    SENT.with(|v| v.borrow_mut().push(message.to_string()));
    if !std::env::args().any(|a| a == "--board-ui") {
        return;
    }
    let mut output = io::stdout().lock();
    let _ = writeln!(output, "@ui\t{message}");
    let _ = output.flush();
}
#[cfg(all(feature = "qa", test))]
thread_local! {
    static SENT: std::cell::RefCell<Vec<String>> = const { std::cell::RefCell::new(Vec::new()) };
}
/// QA only: messages passed to `send` on this thread, including ones the transport would drop.
#[cfg(all(feature = "qa", test))]
pub fn sent() -> Vec<String> {
    SENT.with(|v| v.borrow().clone())
}
#[cfg(all(feature = "qa", test))]
pub fn clear_sent() {
    SENT.with(|v| v.borrow_mut().clear());
}
pub fn setup(s: &mut State, wake: rune::Waker) {
    if !std::env::args().any(|x| x == "--board-ui") {
        return;
    }
    if std::env::args().any(|x| x == "--referee-only") {
        s.events.referee_only();
        s.page = Page::Events;
    }
    let (sender, reader) = sync_channel(40);
    s.input = Some(reader);
    std::thread::spawn(move || {
        for read in io::stdin().lock().lines() {
            let Ok(line) = read else { break };
            if line.len() > 1_048_576 {
                continue;
            }
            if sender.send(line).is_err() {
                return;
            }
            wake();
        }
        let _ = sender.send("closed".into());
        wake();
    });
    send("ready");
}
pub fn poll(s: &mut State, now: f64, tx: &mut Tx) -> bool {
    let mut changed = false;
    while let Some(line) = s.input.as_ref().and_then(|r| r.try_recv().ok()) {
        if line == "closed" {
            tx.quit();
            break;
        }
        s.event(&line, tx);
        changed = true;
    }
    if let Some(until) = s.notice_until {
        if until <= Instant::now() {
            s.notice_until = None;
            s.last_info.clear();
            changed = true;
        } else {
            tx.wake_after(until.saturating_duration_since(Instant::now()));
        }
    }
    if s.page == Page::Events && s.modal == Modal::None {
        changed |= crate::events::poll(s, tx);
    }
    if s.page == Page::Library && s.modal == Modal::None {
        changed |= s.book.drag_tick(now, tx);
    } else {
        s.book.drag = None;
    }
    changed
}
impl State {
    pub fn jump(&mut self, page: Page) {
        if self.events.isolated && page != Page::Events {
            return;
        }
        if page == self.page {
            self.modal = Modal::None;
            self.season_menu = false;
            return;
        }
        self.forward.clear();
        self.back.push(self.page);
        if self.back.len() > 32 {
            self.back.remove(0);
        }
        self.route(page);
    }
    pub fn route(&mut self, page: Page) {
        self.page = page;
        if page == Page::Events {
            crate::events::refresh(self);
        }
        if page == Page::Puzzles {
            send("puzzle\tlist");
        }
        if page == Page::Library {
            send("book");
        }
        self.season_menu = false;
        self.fav_only = false;
        self.modal = Modal::None;
        self.query = TextEdit::new("");
    }
    pub fn go_back(&mut self) {
        if let Some(p) = self.back.pop() {
            self.forward.push(self.page);
            self.route(p);
        }
    }
    pub fn go_next(&mut self) {
        if let Some(p) = self.forward.pop() {
            self.back.push(self.page);
            self.route(p);
        }
    }
    pub fn online(&self) -> bool {
        self.live && flag(&self.desk, "online")
    }
    pub fn stage(&self) -> &str {
        txt(&self.desk, "stage")
    }
    pub fn in_game(&self) -> bool {
        matches!(self.stage(), "playing" | "waiting" | "ready" | "finished")
    }
    pub fn invite(&self) -> &str {
        txt(&self.desk, "invite")
    }
    pub fn invite_incoming(&self) -> bool {
        flag(&self.desk, "incoming")
    }
    pub fn invite_assigned(&self) -> bool {
        flag(&self.desk, "assigned")
    }
    pub fn self_ready(&self) -> bool {
        flag(&self.desk, "self_ready")
    }
    /// Sender waiting for a friend's answer to a direct invitation: the mode is fixed, the deck
    /// may still be replaced and the server revises the pending challenge.
    pub fn invite_waiting(&self) -> bool {
        !self.invite().is_empty() && !self.invite_incoming() && !self.invite_assigned()
    }
    /// The deck picker is usable when there is no invitation, while answering an incoming one, or
    /// while the sender waits for a direct invitation's reply. A confirmed quick-match seat
    /// (assigned, no longer receiving) locks the submitted deck until the match ends.
    pub fn deck_adjustable(&self) -> bool {
        !(self.invite_assigned() && !self.invite_incoming())
    }
    pub fn me(&self) -> &str {
        if !txt(&self.desk, "nickname").is_empty() {
            txt(&self.desk, "nickname")
        } else {
            &self.who.text
        }
    }
    pub fn ranks(&self) -> impl Iterator<Item = &Value> {
        let mode = MODES[self.mode].0;
        arr(&self.summary, "ranks")
            .iter()
            .filter(move |r| txt(r, "mode") == mode)
    }
    pub fn personal(&self, id: &str) -> Option<&Value> {
        arr(&self.summary, "ranks")
            .iter()
            .find(|r| txt(r, "mode") == id && flag(r, "self"))
    }
    /// Normal mode's personal W/L record. It is deliberately outside the ranked table.
    pub fn unranked(&self, id: &str) -> Option<&Value> {
        arr(&self.summary, "unranked")
            .iter()
            .find(|r| txt(r, "mode") == id)
    }
    /// Placement progress for a ranked mode that has not yet played the required games.
    pub fn placement(&self, id: &str) -> Option<&Value> {
        arr(&self.summary, "placements")
            .iter()
            .find(|r| txt(r, "mode") == id)
    }
    pub fn current_pick(&self) -> Option<&Value> {
        arr(&self.desk, "decks")
            .iter()
            .find(|r| flag(r, "selected"))
    }
    pub fn running_label(&self) -> &'static str {
        if self.busy {
            "准备中"
        } else if !self.live {
            if self.local_game {
                "检测到游戏"
            } else {
                "未启动"
            }
        } else if self.settings.kind == "offline"
            && self.live
            && !self.online()
            && !self.pending_login
            && !self.assistant_gone
            && !self.reconnect
        {
            "离线游戏中"
        } else if self.assistant_gone {
            "助手已退出"
        } else if self.reconnect {
            "连接中断"
        } else if self.pending_login {
            "等待登录"
        } else if flag(&self.desk, "queued") {
            "匹配中"
        } else {
            match self.stage() {
                "lobby" => "大厅在线",
                "playing" => "对战中",
                "ready" => "棋盘就绪",
                "waiting" => "等待开局",
                "finished" => "已结算",
                _ => "正在连接",
            }
        }
    }
    pub fn notice(&mut self, t: impl Into<String>) {
        self.last_info = t.into();
        self.notice_until = Some(Instant::now() + Duration::from_secs(6));
    }
    pub fn launch(&mut self, check: bool) {
        if self.busy {
            return;
        }
        if !check && self.live {
            if self.assistant_gone {
                send("relink");
                return;
            }
            if self.pending_login {
                self.modal = Modal::Login;
                return;
            }
            if self.reconnect {
                send("retry");
                self.reconnect = false;
                return;
            }
            send("game");
            return;
        }
        if !self.ready {
            self.notice("请从 FreeHearthstone.exe 打开平台");
            return;
        }
        if !self.installed && self.source.is_empty() {
            self.jump(Page::Tools);
            self.notice("请选择原版炉石所在的文件夹或游戏程序");
            return;
        }
        if !check && !self.installed {
            // First preparation is explicit: explain the copy and offer a location before any
            // file is written. `confirm_prepare` starts the same flow once the player agrees.
            self.last_info.clear();
            self.notice_until = None;
            self.modal = Modal::Prepare;
            return;
        }
        self.begin(check);
    }
    /// Start from the preparation dialog: close it before `busy` so the progress dialog can
    /// replace it, and never reopen it from here.
    pub fn confirm_prepare(&mut self) {
        self.modal = Modal::None;
        if self.busy || self.live {
            return;
        }
        if !self.ready {
            self.notice("请从 FreeHearthstone.exe 打开平台");
            return;
        }
        if !self.installed && self.source.is_empty() {
            self.jump(Page::Tools);
            self.notice("请选择原版炉石所在的文件夹或游戏程序");
            return;
        }
        self.begin(false);
    }
    fn begin(&mut self, check: bool) {
        if self.busy {
            return;
        }
        self.code.clear();
        self.failure.clear();
        self.last_info.clear();
        self.percent = 0;
        self.busy = true;
        self.phase = if check {
            "正在检查环境"
        } else {
            "正在准备游戏"
        }
        .into();
        self.detail.clear();
        send(if check { "check" } else { "start" });
    }
    pub fn login(&mut self) {
        let name = self.who.text.trim();
        if name.is_empty() || name.encode_utf16().count() > 24 || name.chars().any(char::is_control)
        {
            self.hint = "昵称需要 1 至 24 个字符".into();
            return;
        }
        let valid = self.ticket.expose_secret(|key| {
            let key = key.trim();
            if self.settings.kind == "host" {
                send(&format!("connect\t{name}\t{}",if self.team_host{"team-host"}else{"host"}));
                self.team_host=false;
                return true;
            }
            if self.settings.kind == "join" {
                if key.len() != 200 || !key.starts_with("FH1.") || key.chars().any(char::is_control)
                {
                    return false;
                }
            } else if key.len() != 24 || !key.bytes().all(|b| b.is_ascii_hexdigit()) {
                return false;
            }
            // Saving is a launcher-only choice. Host and guest messages keep their original shape.
            if self.settings.kind == "gateway" && self.remember_access {
                send(&format!("connect\t{name}\t{key}\t1"));
            } else {
                send(&format!("connect\t{name}\t{key}"));
            }
            true
        });
        if !valid {
            self.hint = if self.settings.kind == "join" {
                "请粘贴主机本次生成的完整邀请"
            } else {
                "请检查 24 位玩家测试码"
            }
            .into();
            return;
        }
        self.ticket.clear_and_hide();
        self.remember_access = false;
        self.modal = Modal::None;
        self.pending_login = false;
        self.reconnect = false;
        self.hint.clear();
        self.assistant_gone = false;
    }
    pub fn event(&mut self, line: &str, tx: &mut Tx) {
        let p: Vec<&str> = line.split('\t').collect();
        let field = |i: usize| p.get(i).copied().unwrap_or("");
        if !matches!(field(0), "notice" | "info") {
            tx.instant();
        }
        if field(0).starts_with("backup-") {
            crate::backup::event(self, &p);
            return;
        }
        match field(0) {
            "book-begin" | "book-row" | "book-end" | "book-detail" => self.book.ingest(&p),
            "event-view" | "event-error" | "watch-view" | "referee-view" | "referee-error"
            | "referee-busy" => crate::events::receive(self, field(0), field(1)),
            "puzzle-view" | "puzzle-error" | "puzzle-busy" => {
                crate::puzzles::event(self, field(0), field(1))
            }
            "navigate" if !self.busy && self.modal == Modal::None => match field(1) {
                "connections" => crate::settings::open(self),
                "updates" => self.modal = Modal::Release,
                "home" => self.jump(Page::Home),
                "play" => self.jump(Page::Play),
                "library" => self.jump(Page::Library),
                "data" => self.jump(Page::Data),
                "rank" => self.jump(Page::Rank),
                "friends" => self.jump(Page::Friends),
                "tools" => self.jump(Page::Tools),
                "puzzles" => self.jump(Page::Puzzles),
                "events" => self.jump(Page::Events),
                _ => {}
            },
            "peer-ready" | "release" | "connection" | "connection-saved" | "connection-error" => {
                crate::settings::event(self, &p)
            }
            "config" => {
                self.ready = true;
                self.installed = field(1) == "1";
                self.source = field(2).into();
                self.free = field(3).parse().unwrap_or(-1);
                self.session_log = field(4).into();
                self.local_game = field(5).parse::<i32>().unwrap_or(0) > 0;
                self.battle_net = field(6).parse::<i32>().unwrap_or(0) > 0;
                // Fields 7 and 8 are optional for older launchers: missing means the default
                // location with no custom flag.
                self.copy_root = field(7).into();
                self.copy_custom = field(8) == "1";
            }
            "progress" => {
                self.busy = true;
                self.percent = field(1).parse::<i32>().unwrap_or(0).clamp(0, 100);
                self.phase = field(2).into();
                self.detail = field(3).into();
            }
            "failure" => {
                self.code = field(1).into();
                self.failure = field(2).into();
                self.busy = false;
                self.jump(Page::Tools);
            }
            "confirm" => {
                self.can_keep_components = field(2) == "1";
                self.detail = field(1).into();
                self.modal = Modal::Update;
            }
            "info" => self.notice(field(1)),
            "idle" => {
                self.busy = false;
                self.installed = field(1) == "1";
                if self.phase.starts_with("已取消") {
                    self.notice("已取消启动，副本和存档保持不变")
                }
            }
            "game" => {
                self.live = true;
                self.busy = false;
                self.local_game = true;
                self.assistant_gone = false;
                self.desk = Value::Null;
            }
            "offline" => {
                self.events.offline();
                self.settings.guest_ready = false;
                self.live = false;
                self.reconnect = false;
                self.local_game = false;
                self.pending_login = false;
                self.assistant_gone = false;
                self.desk = Value::Null;
                self.modal = Modal::None;
                self.ticket.clear_and_hide();
                self.who = TextEdit::new("");
                self.remember_access = false;
                self.notice(field(1));
            }
            "assistant-exit" => {
                self.assistant_gone = true;
                self.pending_login = false;
                self.modal = Modal::None;
                self.ticket.clear_and_hide();
                self.remember_access = false;
                self.notice(field(1));
            }
            "login" => {
                self.remember_access = false;
                self.ticket.clear_and_hide();
                self.hint = if field(1).contains("\"invalid\":true") {
                    "请检查昵称和测试码，昵称不能含隐藏的格式字符"
                } else if field(1).contains("\"rejected\":true") {
                    if self.settings.kind == "join" {
                        "邀请未通过，请重新粘贴"
                    } else {
                        "测试码未通过，请重新输入"
                    }
                } else {
                    ""
                }
                .into();
                self.pending_login = true;
                self.modal = Modal::Login;
                tx.focus(
                    if self.who.text.is_empty() {
                        "login-name"
                    } else {
                        "login-ticket"
                    },
                    true,
                );
            }
            "problem" => {
                self.reconnect = true;
                self.notice("联机连接暂不可用，请重新连接。")
            }
            "desk" | "notice" | "table" => {
                let Ok(v) = parse_owned(field(1)) else { return };
                if p[0] == "notice" {
                    self.notice(txt(&v, "text"));
                    return;
                }
                if p[0] == "table" {
                    self.summary = v;
                    self.season_menu = false;
                    return;
                }
                let stage = txt(&v, "stage");
                let old_stage = self.stage().to_owned();
                let was_online = self.online();
                if stage == "finished" && old_stage != "finished" {
                    self.jump(Page::Play);
                }
                if stage == "ready" && old_stage != "ready" {
                    self.jump(Page::Play);
                }
                if stage == "waiting" && old_stage == "lobby" {
                    // The invitation was accepted and both seats are bound; leave the now-empty
                    // pending panel and show the match state instead.
                    self.jump(Page::Play);
                }
                if stage == "lobby" && old_stage == "finished" {
                    if self.events.enrolled() {
                        self.events.online_tab();
                        self.jump(Page::Events);
                    } else {
                        self.jump(Page::Friends);
                    }
                }
                if flag(&v, "online") {
                    self.reconnect = false;
                }
                if let Some(i) = MODES.iter().position(|m| m.0 == txt(&v, "mode")) {
                    self.current_game_mode = i;
                }
                if self.invite() != txt(&v, "invite") {
                    if matches!(self.modal, Modal::Answer(..) | Modal::Challenge(..)) {
                        self.modal = Modal::None;
                    }
                    if flag(&v, "incoming") {
                        self.jump(Page::Friends);
                    }
                }
                if !was_online
                    && flag(&v, "online")
                    && self.selected_mode.is_some()
                    && stage == "lobby"
                {
                    let target = self.selected_mode.take().unwrap();
                    if target != self.current_game_mode && txt(&v, "invite").is_empty() {
                        send(&format!("mode\t{}", MODES[target].0))
                    }
                }
                self.desk = v;
            }
            _ => {}
        }
    }
}
