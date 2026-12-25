use rune::{
    SecretInput, TextEdit, Tx,
    rune_json::{Value, parse_owned},
};
use std::io::{self, BufRead, Write};
use std::sync::mpsc::{Receiver, sync_channel};
use std::time::{Duration, Instant};

pub const MODES: [(&str, &str); 3] = [
    ("standard_casual", "标准普通"),
    ("standard_ranked", "标准天梯"),
    ("wild_ranked", "狂野天梯"),
];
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

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Page {
    Home,
    Play,
    Puzzles,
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
    PuzzleEdit,
    Release,
    Login,
    Challenge(String, String, String, i64),
    Answer(String, bool),
    Help,
    Profile(i64),
    History(usize),
    RenameDeck(String),
    ArchiveDeck(String),
    ReadProfiles,
    UseDeck(String),
}
pub struct State {
    pub puzzles: crate::puzzles::Workshop,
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
    pub busy: bool,
    pub percent: i32,
    pub phase: String,
    pub detail: String,
    pub failure: String,
    pub code: String,
    pub live: bool,
    pub ready: bool,
    pub reconnect: bool,
    pub assistant_gone: bool,
    pub who: TextEdit,
    pub ticket: SecretInput,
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
            busy: false,
            percent: 0,
            phase: String::new(),
            detail: String::new(),
            failure: String::new(),
            code: String::new(),
            live: false,
            ready: false,
            reconnect: false,
            assistant_gone: false,
            who: TextEdit::new(""),
            ticket: SecretInput::default(),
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
pub fn send(message: &str) {
    if !std::env::args().any(|a| a == "--board-ui") {
        return;
    }
    if message.len() > 730 || message.contains(['\r', '\n']) {
        return;
    }
    let mut output = io::stdout().lock();
    let _ = writeln!(output, "@ui\t{message}");
    let _ = output.flush();
}
pub fn setup(s: &mut State, wake: rune::Waker) {
    if !std::env::args().any(|x| x == "--board-ui") {
        return;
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
pub fn poll(s: &mut State, _: f64, tx: &mut Tx) -> bool {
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
    changed
}
impl State {
    pub fn jump(&mut self, page: Page) {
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
                send(&format!("connect\t{name}\thost"));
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
            send(&format!("connect\t{name}\t{key}"));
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
                self.detail = field(1).into();
                self.modal = Modal::Update;
            }
            "info" => self.notice(field(1)),
            "idle" => {
                self.busy = false;
                self.installed = field(1) == "1";
                if self.phase.starts_with("已取消") {
                    self.notice("已保留原版组件和存档")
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
                self.settings.guest_ready = false;
                self.live = false;
                self.reconnect = false;
                self.local_game = false;
                self.pending_login = false;
                self.assistant_gone = false;
                self.desk = Value::Null;
                self.modal = Modal::None;
                self.ticket.clear_and_hide();
                self.notice(field(1));
            }
            "assistant-exit" => {
                self.assistant_gone = true;
                self.pending_login = false;
                self.modal = Modal::None;
                self.ticket.clear_and_hide();
                self.notice(field(1));
            }
            "login" => {
                self.hint = if field(1).contains("true") {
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
                if stage == "lobby" && old_stage == "finished" {
                    self.jump(Page::Friends);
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
