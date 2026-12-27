//! Layout and interaction fixtures. None of this module is built into the shipped client.
use crate::model::*;
use rune::rune_json::parse_owned;
pub const SCENES: &[(&str, fn(&mut State))] = &[
    ("shortcut-help", |s| {
        home_offline(s);
        s.modal = Modal::Help;
    }),
    ("component-update", |s| {
        home_offline(s);
        s.settings.version = "0.9.0-preview.17".into();
        s.busy = true;
        s.can_keep_components = true;
        s.modal = Modal::Update;
        s.detail = "副本 0.9.0-preview.16 → 启动器 0.9.0-preview.17。本次更新游戏插件（SoloStone.Plugin.dll）。旧组件备份到副本的 backups 目录，便于回退。原版游戏、存档和个人套牌保持不变，无需重新复制游戏。选择「沿用旧版离线玩」可立即进入，暂时用不了新版功能。".into();
    }),
    ("updates-ready", |s| {
        crate::settings::event(s, &["release", "0.9.0-preview.16", "0.9.0-preview.17",
            "新版本 0.9.0-preview.17 已下载，当前游戏结束后再切换。", "1", "-1", "1", "0",
            "installed", "1", "0.9.0-preview.15"]);
    }),
    ("sites", |s| {
        crate::settings::event(s, &["connection", "gateway", "play.example.org", "play.example.org", "0",
            "play.example.org,west.example.org,legacy.example.org,practice.example.org,next.example.org", "",
            "play.example.org|ok|38;west.example.org|ok|156;legacy.example.org|dns|-1", "0", "play.example.org"]);
        crate::settings::open(s);
    }),
    ("book-scroll", |s| {
        sample(s);
        s.page = Page::Library;
        s.book.ingest(&["book-begin", "black-empire"]);
        for i in 0..18 {
            let id = format!("{i:064x}");
            s.book.ingest(&["book-row", &id, &format!("常用套牌 {:02}", i + 1),
                ["法师", "德鲁伊", "牧师"][i % 3], "1", "30", "0", "0"]);
        }
        s.book.ingest(&["book-end", "18"]);
        s.book.marked = vec![format!("{:064x}", 1), format!("{:064x}", 2)];
        // QA-only projection of the 15-pair fixture used by WildProfileProof, with
        // both identity columns checked against the pinned 258741 zhCN catalog.
        s.book.items = [
            ("活动假人", "GVG_093"), ("齿轮大师", "GVG_013"), ("烈焰轰击", "GVG_001"),
            ("碎雪机器人", "GVG_002"), ("吵吵机器人", "CORE_GVG_085"), ("飞行器", "GVG_084"),
            ("工匠镇技师", "GVG_102"), ("奥术智慧", "CORE_CS2_023"), ("机械跃迁者", "GVG_006"),
            ("机械雪人", "GVG_078"), ("施法者克星X-21", "GVG_091"), ("基维斯", "GVG_094"),
            ("火球术", "CORE_CS2_029"), ("回收机器人", "GVG_106"), ("发条骑士", "AT_096"),
        ].iter().map(|(name, id)| format!("2 × {name} · {id}")).collect();
    }),
    ("waiting-friend", |s| {
        sample(s);
        s.page = Page::Play;
        if let Some(entries) = s.desk.as_object_mut() {
            use rune::rune_json::Value;
            for (key, value) in [
                ("invite", Value::String("pending".into())),
                ("opponent", Value::String("暮色行者".into())),
                ("incoming", Value::Bool(false)),
                ("assigned", Value::Bool(false)),
                ("invite_expires", Value::Int(1_798_223_400_000)),
            ] {
                entries.retain(|(k, _)| k != key);
                entries.push((key.into(), value));
            }
        }
    }),
    ("updates", |s| {
        crate::settings::event(
            s,
            &[
                "release",
                "0.9.0-preview.12",
                "0.9.0-preview.13",
                "发现新版本 0.9.0-preview.13",
                "1",
                "-1",
                "1",
                "0",
            ],
        );
    }),
    ("referee",|s| {s.page=Page::Events;s.events.referee_only();}),
    ("events", |s| {
        sample(s);
        s.page = Page::Events;
        crate::events::receive(s,"event-view",r#"{"stage":"list","rooms":[{"id":"preview","mode":"wild_casual","title":"双桌交换 · 2v2","profile":"默认规则","revision":1,"regulation":8,"seats":["北方选手","","",""]}]}"#);
    }),
    ("event-draft", |s| {
        sample(s);
        s.page = Page::Events;
        crate::events::receive(s,"event-view",r#"{"stage":"draft","side":1,"slot":1,"captain":true,"room":{"id":"preview","mode":"wild_casual","revision":3,"regulation":8,"seats":["北方选手","小队成员乙","对方队长","非常长的中文名字用于查看是否截断"],"title":"双桌交换 · 2v2"},"remaining_ms":32400,"panel":{"step":1,"count":1,"subject":"Hero","intent":"Ban","actors":"One","may_submit":true,"choices":[{"key":"HERO_01","label":"战士"},{"key":"HERO_02","label":"萨满"},{"key":"HERO_03","label":"潜行者"},{"key":"HERO_04","label":"圣骑士"},{"key":"HERO_05","label":"猎人"},{"key":"HERO_06","label":"德鲁伊"},{"key":"HERO_07","label":"术士"},{"key":"HERO_08","label":"法师"},{"key":"HERO_09","label":"牧师"},{"key":"HERO_10","label":"恶魔猎手"}],"results":[{"step":0,"subject":"Hero","intent":"Ban","two":["死亡骑士"]}]},"schedule":["依次禁用职业 · 30 秒","同时禁用卡牌 · 40 秒","构筑 · 180 秒","确认 · 60 秒"]}"#);
    }),
    ("event-watch", |s| {
        sample(s);
        s.page = Page::Events;
        crate::events::preview_watch(s);
    }),
    ("puzzles", |s| {
        s.page = Page::Puzzles;
        crate::puzzles::event(s, "puzzle-view", include_str!("qa-puzzle.json"));
    }),
    ("host-ready", |s| {
        sample(s);
        crate::settings::event(
            s,
            &[
                "connection",
                "host",
                "192.0.2.8:17890",
                "我是主机 · 192.0.2.8:17890",
                "0",
                "",
                "",
            ],
        );
        s.settings.guest_ready = true;
    }),
    ("host-login", |s| {
        s.settings.kind = "host".into();
        s.settings.label = "我是主机 · 192.0.2.8:17890".into();
        s.modal = Modal::Login;
    }),
    ("join-login", |s| {
        s.settings.kind = "join".into();
        s.settings.label = "直连 · 192.0.2.8:17890".into();
        s.modal = Modal::Login;
    }),
    ("connection", |s| {
        crate::settings::event(
            s,
            &[
                "connection",
                "gateway",
                "play.example.org",
                "play.example.org",
                "0",
                "play.example.org",
                "",
            ],
        );
        crate::settings::open(s);
    }),
    ("collection", |s| {
        s.page = Page::Library;
        s.ready = true;
    }),
    ("library", |s| {
        sample(s);
        s.page = Page::Library;
        s.book.ingest(&["book-begin", "black-empire"]);
        for (i, (title, hero, format, main, side, pending)) in [
            ("远航 · 海盗节奏", "潜行者", "1", "30", "0", "0"),
            ("星界旅人", "德鲁伊", "1", "40", "6", "29"),
            ("冰霜试验", "法师", "2", "30", "0", "0"),
            ("风暴前线", "萨满", "2", "30", "0", "0"),
        ]
        .into_iter()
        .enumerate()
        {
            let id = format!("{i:064x}");
            s.book
                .ingest(&["book-row", &id, title, hero, format, main, side, pending]);
        }
        s.book.ingest(&["book-end", "4"]);
        s.book.items = vec![
            "2 × 吸血药膏 · ICC_221".into(),
            "1 × 弑君 · LOOT_542".into(),
            "2 × 致命药膏 · CS2_074".into(),
            "2 × 伺机待发 · EX1_145".into(),
        ];
    }),
    ("home", |s| {
        sample(s);
    }),
    ("home-offline", |s| {
        home_offline(s);
    }),
    ("home-gateway", |s| {
        home_gateway(s);
    }),
    ("home-host", |s| {
        base(s);
        s.installed = true;
        crate::settings::event(
            s,
            &[
                "connection",
                "host",
                "192.0.2.8:17890",
                "我是主机 · 192.0.2.8:17890",
                "0",
                "hub.example",
                "",
            ],
        );
    }),
    ("prepare", |s| {
        home_gateway(s);
        s.launch(false);
    }),
    ("prepare-custom", |s| {
        home_gateway(s);
        s.launch(false);
        s.copy_root = CUSTOM_COPY_ROOT.into();
        s.copy_custom = true;
        s.free = 156;
        // Same wording the launcher sends after a successful location change.
        s.notice(format!(
            "副本位置已设为 {CUSTOM_COPY_ROOT}。点击开始准备后才会复制并校验，原版游戏不会被改动或备份。"
        ));
    }),
    ("rank", |s| {
        sample(s);
        s.page = Page::Rank;
    }),
    ("empty", |s| {
        s.page = Page::Rank;
    }),
    ("profile", |s| {
        sample(s);
        s.page = Page::Rank;
        s.modal = Modal::Profile(1);
    }),
    ("data", |s| {
        sample(s);
        s.page = Page::Data;
    }),
    ("play", |s| {
        sample(s);
        s.page = Page::Play;
    }),
    ("rules", |s| {
        sample(s);
        s.page = Page::Play;
        s.current_game_mode = 2;
        s.desk["mode"] = "wild_ranked".into();
        s.desk["profile"] = "lasting-poison".into();
        s.desk["policy_title"] = "吸血药膏 · 随武器持续".into();
        s.summary["profiles"] = parse_owned(r#"[{"id":"lasting-poison","title":"吸血药膏 · 随武器持续","modes":["wild_ranked"],"revision":1},{"id":"training-clock","title":"计时练习 · 60 / 90 / 30 秒","modes":["standard_casual","standard_ranked","wild_ranked"],"revision":1}]"#).unwrap();
    }),
    ("social", |s| {
        sample(s);
        s.page = Page::Friends;
    }),
    ("tools", |s| {
        sample(s);
        s.page = Page::Tools;
    }),
    ("tools-setup", |s| {
        home_gateway(s);
        s.page = Page::Tools;
    }),
    ("tools-custom-location", |s| {
        home_gateway(s);
        s.copy_root = CUSTOM_COPY_ROOT.into();
        s.copy_custom = true;
        s.free = 156;
        s.page = Page::Tools;
    }),
    ("backup", |s| {
        s.page = Page::Tools;
        crate::backup::open(s);
        for (key, files, bytes) in [
            ("platform", 1u32, 243u64),
            ("saves", 18, 2_412_544),
            ("decks", 6, 13_208),
            ("host-rules", 1, 162),
            ("match-notes", 4, 512),
            ("match-decks", 2, 1_840),
            ("receipts", 3, 4_096),
        ] {
            let files = files.to_string();
            let bytes = bytes.to_string();
            crate::backup::event(s, &["backup-item", key, &files, &bytes]);
        }
        crate::backup::event(s, &["backup-scan-done", "35"]);
    }),
    ("backup-import", |s| {
        s.page = Page::Tools;
        crate::backup::open(s);
        for (key, files, bytes) in [
            ("platform", 1u64, 243u64),
            ("saves", 18, 2_412_544),
            ("decks", 6, 13_208),
            ("host-rules", 1, 162),
        ] {
            let files = files.to_string();
            let bytes = bytes.to_string();
            crate::backup::event(s, &["backup-item", key, &files, &bytes]);
        }
        crate::backup::event(s, &["backup-scan-done", "26"]);
        crate::backup::event(s, &["backup-preview-begin", "FreeHearthstone-Backup-20261225-213000.fhb", "2026-12-25 21:30", "4", "2426157"]);
        for (key, files, bytes) in [
            ("platform", 1u64, 243u64),
            ("saves", 18, 2_412_544),
            ("decks", 6, 13_208),
            ("host-rules", 1, 162),
        ] {
            let files = files.to_string();
            let bytes = bytes.to_string();
            crate::backup::event(s, &["backup-archive-item", key, &files, &bytes]);
        }
        crate::backup::event(s, &["backup-preview-done"]);
    }),
    ("login-remember", |s| {
        home_gateway(s);
        s.pending_login = true;
        s.live = true;
        s.remember_access = true;
        s.modal = Modal::Login;
    }),
    ("gateway-saved", |s| {
        home_gateway(s);
        s.settings.presets.extend(["cup.example".into(), "friends.example:18443".into(), "test.example".into()]);
        s.settings.builtin.push("hub.example".into());
        s.settings.remembered_access = true;
        crate::settings::open(s);
    }),
    ("gateway-forget", |s| {
        home_gateway(s);
        s.settings.remembered_access = true;
        crate::settings::open(s);
        s.settings.confirm_forget = true;
    }),
    ("login", |s| {
        home_gateway(s);
        s.pending_login = true;
        s.live = true;
        s.ready = true;
        s.modal = Modal::Login;
    }),
    ("progress", |s| {
        s.busy = true;
        s.phase = "3 / 4    复制并校验游戏文件  52%".into();
        s.percent = 75;
        s.detail = "完成后自动进入下一步，请保持战网关闭。".into();
    }),
    ("win", |s| {
        sample(s);
        s.desk["stage"] = "finished".into();
        s.desk["outcome"] = 1.into();
        s.desk["reason"] = "concede".into();
        s.page = Page::Play;
    }),
];
const SOURCE: &str = r"C:\Program Files (x86)\Hearthstone";
const COPY_ROOT: &str = r"C:\ProgramData\SoloStoneBoard-0123456789abcdef0123\SoloStoneMods";
/// A chosen base still gets the per-account SoloStoneBoard-<hash>\SoloStoneMods layout.
pub(crate) const CUSTOM_COPY_ROOT: &str =
    r"D:\FreeHearthstone\SoloStoneBoard-0123456789abcdef0123\SoloStoneMods";
const VERSION: &str = "0.9.0-preview.20";
const SESSION_LOG: &str = "FreeHearthstone-20261225-000000-0000000000.txt";
/// Shared starting point for preview states: a prepared launcher that has answers for `config`.
fn base(s: &mut State) {
    s.settings.version = VERSION.into();
    s.ready = true;
    s.free = 87;
    s.source = SOURCE.into();
    s.copy_root = COPY_ROOT.into();
    s.copy_custom = false;
    s.session_log = SESSION_LOG.into();
}
/// Default install before the first preparation: gateway saved, original folder chosen, no copy yet.
fn home_gateway(s: &mut State) {
    base(s);
    crate::settings::event(
        s,
        &[
            "connection",
            "gateway",
            "hub.example",
            "hub.example",
            "0",
            "hub.example",
            "",
        ],
    );
}
/// A prepared machine that chose offline play and has not started the game yet.
fn home_offline(s: &mut State) {
    base(s);
    s.installed = true;
    crate::settings::event(
        s,
        &["connection", "offline", "", "离线", "0", "hub.example", ""],
    );
}
pub fn sample(s: &mut State) {
    s.settings.version = VERSION.into();
    crate::settings::event(
        s,
        &[
            "connection",
            "gateway",
            "play.example.org",
            "play.example.org",
            "0",
            "play.example.org",
            "",
        ],
    );
    s.ready = true;
    s.live = true;
    s.free = 87;
    s.installed = true;
    s.local_game = true;
    s.source = SOURCE.into();
    s.copy_root = COPY_ROOT.into();
    s.copy_custom = false;
    s.current_game_mode = 1;
    s.session_log = SESSION_LOG.into();
    let names = [
        "北境守望者",
        "暮色行者",
        "熔火之心",
        "漫长旅途",
        "星穹航线",
        "远山有风",
        "Annie",
        "筑梦师",
        "西风渡",
        "银翼之歌",
        "云上旅人",
        "微光",
        "火羽术士",
        "迟暮",
        "晴天",
        "云海",
    ];
    let mut ranks = Vec::new();
    let mut history = Vec::new();
    let mut roster = Vec::new();
    let mut unranked = String::new();
    for (i, name) in names.iter().enumerate() {
        let rank = i + 1;
        let w = 74 - i * 3;
        let l = 17 + i;
        let rating = 2190 - i as i64 * 37;
        let rd = 62 + i as i64 * 4;
        // The ladder lists only ranked modes. Normal play is a separate personal record.
        for id in ["standard_ranked", "wild_ranked"] {
            ranks.push(format!(r#"{{"name":"{name}","mode":"{id}","rank":{rank},"wins":{w},"losses":{l},"ties":1,"rating":{rating},"rating_deviation":{rd},"self":{},"streak":{},"tag":"a{:05}"}}"#,i==3,i%4,12349+i));
        }
        if i == 3 {
            unranked = format!(r#"{{"mode":"standard_casual","wins":{w},"losses":{l},"ties":1,"streak":2}},{{"mode":"wild_casual","wins":6,"losses":3,"ties":1,"streak":1}}"#);
        }
        if i % 3 != 0 {
            history.push(format!(r#"{{"mode":"{}","ended_utc":{},"outcome":{},"reason":"game_over","hero":"HERO_08","opponent_hero":"HERO_01","rival":"{name}"}}"#,MODES[i%MODES.len()].0,1798154880-i*820,if i%2==0{1}else{-1}))
        }
        if i != 3 {
            roster.push(format!(
                r#"{{"id":"hou-{:032x}","name":"{name}","favorite":{},"online":{},"busy":{}}}"#,
                187245 + i,
                i < 3,
                i < 11,
                i % 5 == 1
            ));
        }
    }
    s.summary = parse_owned(&format!(
        r#"{{"season":"all","available":["2026-12","2026-11"],"ranks":[{}],"history":[{}],"unranked":[{}],"placements":[]}}"#,
        ranks.join(","),
        history.join(","),
        unranked
    ))
    .unwrap();
    let decks = [
        "深海法师",
        "元素咆哮",
        "暗影蔓延",
        "星界守护",
        "破晓骑士",
        "霜火交织",
        "暴风突袭",
        "时光守卫",
        "圣光之誓",
        "冰川之心",
        "原始之怒",
    ];
    let choices: Vec<_> = decks
        .iter()
        .enumerate()
        .map(|(i, name)| {
            format!(
                r#"{{"index":{i},"name":"{name}","hero":"{}","selected":{}}}"#,
                ["法师", "萨满", "术士", "德鲁伊", "圣骑士"][i % 5],
                i == 1
            )
        })
        .collect();
    s.desk=parse_owned(&format!(r#"{{"stage":"lobby","mode":"standard_ranked","online":true,"number":"hou-00000000000000000000000000030392","nickname":"漫长旅途","available":true,"selected":true,"roster":[{}],"decks":[{}],"turn":14,"opponent":"暮色行者"}}"#,roster.join(","),choices.join(","))).unwrap();
}
