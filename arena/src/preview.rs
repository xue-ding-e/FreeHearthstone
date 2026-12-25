//! Layout and interaction fixtures. None of this module is built into the shipped client.
use crate::model::*;
use rune::rune_json::parse_owned;
pub const SCENES: &[(&str, fn(&mut State))] = &[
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
    ("login", |s| {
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
pub fn sample(s: &mut State) {
    s.settings.version = "0.9.0-preview.13".into();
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
    s.current_game_mode = 1;
    s.session_log = "FreeHearthstone-20261225-000000-0000000000.txt".into();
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
    for (i, name) in names.iter().enumerate() {
        let rank = i + 1;
        let w = 74 - i * 3;
        let l = 17 + i;
        let st = w.saturating_sub(l);
        for (id, _) in MODES {
            ranks.push(format!(r#"{{"name":"{name}","mode":"{id}","rank":{rank},"wins":{w},"losses":{l},"ties":1,"stars":{st},"self":{},"streak":{},"tag":"a{:05}"}}"#,i==3,i%4,12349+i));
        }
        if i % 3 != 0 {
            history.push(format!(r#"{{"mode":"{}","ended_utc":{},"outcome":{},"reason":"game_over","hero":"HERO_08","opponent_hero":"HERO_01","rival":"{name}"}}"#,MODES[i%3].0,1798154880-i*820,if i%2==0{1}else{-1}))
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
        r#"{{"season":"all","available":["2026-12","2026-11"],"ranks":[{}],"history":[{}]}}"#,
        ranks.join(","),
        history.join(",")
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
