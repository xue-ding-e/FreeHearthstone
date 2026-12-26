use crate::{
    art::*,
    model::*,
    ui::{outcome_color, section},
};
use rune::{El, ScrollSpec, TextStyle, col, el, rune_json::Value, text_input};

pub fn season(s: &State) -> El {
    let selected = txt(&s.summary, "season");
    let label = if selected == "all" || selected.is_empty() {
        "全部时间"
    } else {
        selected
    };
    active(
        bar()
            .key("season")
            .h(33.)
            .px(13.)
            .gap(10.)
            .radius(4.)
            .fill(c(0x543622)),
    )
    .child(muted("赛季"))
    .child(t(label, 14., 590., INK))
    .child(t("▾", 12., 600., AMBER))
    .on_press(|s: &mut State| {
        if !s.online() {
            s.notice("登录后可按赛季查询");
            return;
        }
        if s.in_game() {
            s.notice("本局结束回到大厅后即可查询");
            return;
        }
        s.season_menu = !s.season_menu;
    })
}
pub fn season_popup(s: &State, w: f32, h: f32) -> El {
    let mut options = panel().absolute(w - 225., 128.).w(180.).padding(6.).gap(2.);
    let months = arr(&s.summary, "available");
    let count = months.len() + 1;
    options = options
        .h(((count as f32) * 36. + 12.).min(h - 185.))
        .scroll(ScrollSpec::default());
    for p in std::iter::once("all").chain(months.iter().filter_map(Value::as_str)) {
        let value = p.to_string();
        let label = if p == "all" { "全部时间" } else { p };
        options = options.child(
            active(
                bar()
                    .px(14.)
                    .h(34.)
                    .min_h(34.)
                    .w_full()
                    .key(format!("season-{p}")),
            )
            .child(t(
                label,
                14.,
                560.,
                if p == txt(&s.summary, "season") {
                    AMBER
                } else {
                    INK
                },
            ))
            .on_press(move |s: &mut State| {
                if s.online() && !s.in_game() {
                    send(&format!("stats\t{value}"))
                }
                s.season_menu = false;
            }),
        );
    }
    let options = crate::scroll::attach(options);
    el().absolute(0., 0.)
        .size(w, h)
        .hit()
        .child(
            el().absolute(0., 0.)
                .size(w, h)
                .on_press(|s: &mut State| s.season_menu = false),
        )
        .child(options)
}
fn mode_tabs(s: &State) -> El {
    let mut tabs = bar().h(55.).w_full().center().fill(c(0x382011)).gap(20.);
    // Only ranked queues belong on the ladder. Normal matches are recorded separately and never
    // enter this table, so there is no casual tab to confuse MMR with a social win count.
    for i in [1usize, 2] {
        let label = MODES[i].1;
        let selected = i == s.mode;
        tabs = tabs.child(
            active(el().center().size(126., 55.).key(format!("rank-mode-{i}")))
                .child(t(
                    label,
                    16.,
                    if selected { 710. } else { 480. },
                    if selected { AMBER } else { 0xdaccbd },
                ))
                .on_press(move |s: &mut State| {
                    s.mode = i;
                    s.query = rune::TextEdit::new("");
                    s.score_sort = 0;
                }),
        );
    }
    tabs
}
fn podium(p: Option<&Value>, rank: i64, w: f32, h: f32) -> El {
    let featured = rank == 1;
    let (a, b, _) = medal(rank);
    let base = if featured { h * 0.28 } else { h * 0.33 };
    let label = match rank {
        1 => "TOP ONE",
        2 => "TOP TWO",
        _ => "TOP THREE",
    };
    let center = base + 47.;
    let mut stand = el()
        .size(w, h)
        .key(format!("podium-{rank}"))
        .clip_soft(0.)
        .child(
            el().absolute(0., center)
                .size(w, h - center)
                .gradient(c(b).alpha(0.51), c(0x3e2618)),
        )
        .child(podium_art(w, h, rank).absolute(0., 0.))
        .child(
            t(label, if w < 351. { 21. } else { 27. }, 850., a)
                .color(c(a).alpha(0.25))
                .absolute(w - if w < 351. { 126. } else { 165. }, center + 3.),
        );
    let title = p.map_or("虚位以待", |v| txt(v, "name"));
    stand = stand
        .child(
            el().size(66., 66.)
                .radius(33.)
                .border(2., c(a))
                .fill(c(0x462c1c))
                .center()
                .absolute((w - 66.) / 2., base - 40.)
                .child(if p.is_some() {
                    sigil(title, 58.)
                } else {
                    t(format!("0{rank}"), 22., 750., a)
                }),
        )
        .child(
            el().absolute(4., base + 24.)
                .size(w - 8., 23.)
                .center()
                .child(t(title, 16., 690., a)),
        );
    if let Some(v) = p {
        let score = num(v, "rating");
        let area = h - center;
        let m = if w < 362. { 13. } else { 20. };
        let metric = |n: String, label: &str| {
            col()
                .gap(1.)
                .w(77.)
                .child(t(label, 12., 520., 0xe6dcd1))
                .child(t(n, 18., 690., INK))
        };
        stand = stand
            .child(
                col()
                    .absolute(m, center + (area - 85.) * 0.5)
                    .gap(7.)
                    .child(
                        bar()
                            .gap(12.)
                            .child(metric(num(v, "wins").to_string(), "胜场"))
                            .child(metric(games(v).to_string(), "场次")),
                    )
                    .child(
                        bar()
                            .gap(12.)
                            .child(metric(num(v, "streak").to_string(), "连胜"))
                            .child(metric(rate(v), "胜率")),
                    ),
            )
            .child(
                mmr_badge(score, rank).absolute(w - 124., center + area * 0.55 - 11.),
            )
            .on_press(move |s: &mut State| s.modal = Modal::Profile(rank))
            .hover_fill(c(0x5e3d27));
    } else {
        stand = stand.child(
            el().absolute(0., center + 10.)
                .size(w, h - center - 14.)
                .center()
                .child(muted("等待更多玩家完成对战")),
        );
    }
    stand
}
pub fn search(s: &State, w: f32, hint: &str) -> El {
    bar()
        .size(w, 34.)
        .gap(8.)
        .px(10.)
        .radius(4.)
        .fill(c(0x311c0f))
        .border(1., c(0x624735))
        .child(glyph("search", MUTED))
        .child(
            text_input(&s.query, TextStyle::new(14., 460.))
                .single_line()
                .key("filter")
                .label(hint.to_owned())
                .placeholder(hint.to_owned(), c(MUTED))
                .color(c(INK))
                .grow(1.)
                .min_w(0.)
                .on_edit(|s: &mut State| &mut s.query),
        )
}
pub fn leaderboard(s: &State, w: f32, h: f32) -> El {
    let margin = if w >= 1200. { 42. } else { 26. };
    let width = w - 2. * margin;
    let hp = (h * 0.35).clamp(216., 295.);
    let mut controls = bar().h(60.).w_full().gap(3.);
    for (i, label) in ["综合排名", "胜率", "连胜"].iter().enumerate() {
        controls = controls.child(tab(
            label,
            &format!("sort-{i}"),
            s.score_sort == i,
            move |s| s.score_sort = i,
        ));
    }
    controls = controls
        .child(fill())
        .child(search(s, 199., "昵称 / 编号后六位"))
        .child(el().w(9.))
        .child(season(s))
        .child(
            active(el().size(36., 32.).center().key("rank-refresh").label("刷新排行榜"))
                .child(glyph("refresh", MUTED))
                .on_press(|s: &mut State| {
                    if s.online() && !s.in_game() {
                        send("refresh");
                        s.notice("正在更新榜单")
                    } else {
                        s.notice("请先登录并回到好友大厅")
                    }
                }),
        );
    let mut podiums = bar().w_full().gap(16.);
    for n in [2, 1, 3] {
        podiums = podiums.child(podium(
            s.ranks().find(|r| num(r, "rank") == n),
            n,
            (width - 32.) / 3.,
            hp,
        ));
    }
    let metrics = [
        "场次",
        "胜场",
        "负场",
        "平局",
        "胜率",
        "连胜",
        "MMR",
    ];
    let mw = if width < 1060. { 76. } else { 92. };
    let sw = if width < 1060. { 110. } else { 132. };
    let mut labels = bar()
        .h(39.)
        .w_full()
        .px(15.)
        .fill(c(0x361f11))
        .child(muted("排名").w(71.))
        .child(muted("玩家").grow(1.))
        .child(muted("编号").w(99.));
    for (i, label) in metrics.iter().enumerate() {
        labels = labels.child(
            el().w(if i == 6 { sw } else { mw })
                .center()
                .child(muted(*label)),
        );
    }
    let mut rows = col()
        .grow(1.)
        .min_h(0.)
        .w_full()
        .key(format!("ranks-{}-{}", s.mode, s.score_sort))
        .scroll(ScrollSpec::default());
    let filter = s.query.text.trim().to_lowercase();
    let full = s.score_sort != 0 || !filter.is_empty();
    let mut data: Vec<&Value> = s
        .ranks()
        .filter(|r| {
            (full || num(r, "rank") > 3)
                && (filter.is_empty()
                    || txt(r, "name").to_lowercase().contains(&filter)
                    || txt(r, "tag").to_lowercase().contains(&filter))
        })
        .collect();
    match s.score_sort {
        1 => data.sort_by_key(|r| std::cmp::Reverse(num(r, "wins") * 1_000_000 / games(r).max(1))),
        2 => data.sort_by_key(|r| std::cmp::Reverse(num(r, "streak"))),
        _ => {}
    }
    if data.is_empty() {
        let msg = if !filter.is_empty() {
            "没有匹配的玩家"
        } else if s.ranks().next().is_some() {
            "本期上榜玩家已全部显示在上方"
        } else if s.online() {
            "本赛季还没有完成定级的玩家"
        } else {
            "连接大厅后同步真实榜单"
        };
        rows = rows.child(
            el().center()
                .w_full()
                .h(90.)
                .child(t(msg, 15., 500., MUTED)),
        );
    }
    for (i, r) in data.into_iter().enumerate() {
        let rank = num(r, "rank");
        let you = flag(r, "self");
        let name = txt(r, "name");
        let mut tr = active(
            bar()
                .key(format!("rank-line-{rank}"))
                .w_full()
                .h(56.)
                .min_h(56.)
                .px(15.)
                .fill(c(if you {
                    0x552f16
                } else if i % 2 == 0 {
                    0x412819
                } else {
                    0x3b2416
                })),
        )
        .child(t(format!("  {rank}"), 18., 670., INK).w(71.))
        .child(
            bar()
                .grow(1.)
                .min_w(0.)
                .gap(11.)
                .child(sigil(name, 34.))
                .child(
                    t(name, 15., 570., if you { AMBER } else { 0xf6d18a })
                        .min_w(0.)
                        .grow(1.),
                ),
        )
        .child(t(format!("#{}", txt(r, "tag")), 13., 470., MUTED).w(99.));
        for (j, value) in [
            games(r).to_string(),
            num(r, "wins").to_string(),
            num(r, "losses").to_string(),
            num(r, "ties").to_string(),
            rate(r),
            num(r, "streak").to_string(),
        ]
        .into_iter()
        .enumerate()
        {
            tr = tr.child(el().w(mw).center().child(t(
                value,
                15.,
                550.,
                if j == 4 { INK } else { 0xf1e7da },
            )));
        }
        tr = tr.child(el().w(sw).center().child(mmr_badge(num(r, "rating"), rank)));
        rows = rows.child(tr.on_press(move |s: &mut State| s.modal = Modal::Profile(rank)));
    }
    let rows = crate::scroll::attach(rows);
    let me = s.personal(MODES[s.mode].0);
    let mine = if let Some(p) = me {
        format!(
            "第 {} 名   ·   MMR {}   ·   {} 场   /   胜率 {}",
            num(p, "rank"),
            num(p, "rating"),
            games(p),
            rate(p)
        )
    } else if let Some(p) = s.placement(MODES[s.mode].0) {
        format!(
            "定级中 {} / {} 场   ·   完成定级后进入天梯",
            num(p, "games"),
            num(p, "required")
        )
    } else {
        "暂未上榜   ·   本赛季完成至少 1 场天梯后显示".to_owned()
    };
    let bottom = bar()
        .h(42.)
        .w_full()
        .px(14.)
        .gap(12.)
        .fill(c(0x311e15))
        .child(t("我的排名", 13., 580., AMBER))
        .child(t(mine, 13., 550., INK))
        .child(fill())
        .child(muted(if s.score_sort == 0 && filter.is_empty() {
            "MMR 越高排名越前 · 每局重算 · 无段位保护 · 前 100 名"
        } else {
            "当前为查看排序/筛选，名次仍以综合 MMR 排名为准"
        }));
    col().size(w, h).child(mode_tabs(s)).child(
        col()
            .w_full()
            .px(margin)
            .h(h - 55.)
            .child(controls)
            .child(podiums)
            .child(labels)
            .child(rows)
            .child(bottom),
    )
}
pub fn stats(s: &State, w: f32, h: f32) -> El {
    let mut heading = bar()
        .h(64.)
        .w_full()
        .child(section("个人数据", "PLAYER RECORD"))
        .child(fill())
        .child(season(s));
    if s.summary != Value::Null && !s.online() {
        heading = heading.child(muted("  上次同步"));
    }
    let mut totals = bar().gap(15.).w_full();
    for i in MODE_ORDER {
        let (mode, name) = MODES[i];
        let ranked = is_ranked(i);
        // Normal matches keep their own W/L record; they never borrow a ranked row or rating.
        let info = if ranked {
            s.personal(mode)
        } else {
            s.unranked(mode)
        };
        let placement = if ranked && info.is_none() {
            s.placement(mode)
        } else {
            None
        };
        let ratio = info.map(rate).unwrap_or_else(|| "—".into());
        let number = info
            .map(|p| games(p).to_string())
            .or_else(|| placement.map(|p| num(p, "games").to_string()))
            .unwrap_or_else(|| "—".into());
        let score = if !ranked {
            if info.is_some() {
                "不计排名".to_string()
            } else {
                "暂无对局".to_string()
            }
        } else if let Some(p) = s.personal(mode) {
            format!("MMR {} · 第 {} 名", num(p, "rating"), num(p, "rank"))
        } else if let Some(p) = s.placement(mode) {
            format!("定级中 {}/{}", num(p, "games"), num(p, "required"))
        } else {
            "未上榜".to_string()
        };
        let wl = if let Some(p) = info {
            format!(
                "{} 胜    {} 负    {} 平",
                num(p, "wins"),
                num(p, "losses"),
                num(p, "ties")
            )
        } else if placement.is_some() {
            format!(
                "定级赛进行中 · 共 {} 场",
                num(placement.unwrap(), "required")
            )
        } else {
            "暂无战绩".into()
        };
        totals = totals.child(
            active(
                panel()
                    .w((w - 125.) / 4.)
                    .h(152.)
                    .padding(if w < 1200. { 12. } else { 16. })
                    .gap(12.)
                    .key(format!("stats-{i}")),
            )
            .child(
                bar()
                    .w_full()
                    .justify_between()
                    .child(t(name, 16., 640., INK))
                    .child(t(score, 13., 520., GOLD)),
            )
            .child(
                bar()
                    .gap(8.)
                    .child(t(ratio, 28., 720., AMBER))
                    .child(muted("胜率"))
                    .child(fill())
                    .child(t(number, 23., 670., INK))
                    .child(muted("场")),
            )
            .child(t(wl, 14., 500., MUTED))
            .on_press(move |s: &mut State| {
                if !ranked {
                    s.history_mode = i + 1;
                    s.notice(format!("{}不计入排名，下方显示对应战绩。", MODES[i].1));
                } else {
                    s.mode = i;
                    s.jump(Page::Rank);
                }
            }),
        );
    }
    let mut filter = bar()
        .w_full()
        .h(65.)
        .gap(4.)
        .child(section("最近对局", ""))
        .child(fill());
    for i in std::iter::once(0).chain(MODE_ORDER.map(|index| index + 1)) {
        let label = if i == 0 { "全部" } else { MODES[i - 1].1 };
        filter = filter.child(tab(
            label,
            &format!("hist-mode-{i}"),
            s.history_mode == i,
            move |s| s.history_mode = i,
        ));
    }
    let mut list = col()
        .grow(1.)
        .w_full()
        .min_h(0.)
        .key(format!("history-list-mode-{}", s.history_mode))
        .scroll(ScrollSpec::default());
    let mut count = 0;
    for (idx, g) in arr(&s.summary, "history").iter().enumerate() {
        if s.history_mode > 0 && MODES[s.history_mode - 1].0 != txt(g, "mode") {
            continue;
        }
        count += 1;
        let outcome = num(g, "outcome");
        list = list.child(
            active(
                bar()
                    .min_h(57.)
                    .h(57.)
                    .w_full()
                    .px(20.)
                    .gap(20.)
                    .key(format!("history-{idx}"))
                    .fill(c(if count % 2 == 0 { 0x3a2213 } else { PANEL })),
            )
            .child(t(result_text(outcome), 15., 650., outcome_color(outcome)).w(55.))
            .child(muted(mode_name(txt(g, "mode"))).w(86.))
            .child(t(txt(g, "rival"), 15., 630., INK).grow(1.).min_w(0.))
            .child(
                t(
                    format!(
                        "{}    /    {}",
                        hero(txt(g, "hero")),
                        hero(txt(g, "opponent_hero"))
                    ),
                    14.,
                    480.,
                    0xe7d5c0,
                )
                .w(190.),
            )
            .child(muted(reason_text(txt(g, "reason"))).w(85.))
            .child(muted(when(num(g, "ended_utc"))).w(127.))
            .child(glyph("next", MUTED))
            .on_press(move |s: &mut State| s.modal = Modal::History(idx)),
        );
    }
    if count == 0 {
        list = list.child(
            col()
                .h(170.)
                .center()
                .gap(14.)
                .child(t("暂无已结算的对局", 17., 640., INK))
                .child(muted("完成对局后回到大厅，最近 60 场战绩将在这里更新。"))
                .child(key("前往对战", "go-play", true, |s| s.jump(Page::Play))),
        );
    }
    let list = crate::scroll::attach(list);
    col()
        .size(w, h)
        .px(40.)
        .py(10.)
        .child(heading)
        .child(totals)
        .child(filter)
        .child(list)
}
fn hero(id: &str) -> &'static str {
    match id.get(0..7).unwrap_or("") {
        "HERO_01" => "战士",
        "HERO_02" => "萨满",
        "HERO_03" => "潜行者",
        "HERO_04" => "圣骑士",
        "HERO_05" => "猎人",
        "HERO_06" => "德鲁伊",
        "HERO_07" => "术士",
        "HERO_08" => "法师",
        "HERO_09" => "牧师",
        "HERO_10" => "恶魔猎手",
        "HERO_11" => "死亡骑士",
        _ => "其他职业",
    }
}
pub fn detail(mut body: El, s: &State) -> El {
    let mut facts: Vec<(&str, String)> = vec![];
    if let Modal::Profile(rank) = s.modal {
        if let Some(r) = s.ranks().find(|r| num(r, "rank") == rank) {
            body = body.child(bar().gap(14.).child(sigil(txt(r, "name"), 50.)).child(t(
                txt(r, "name"),
                20.,
                680.,
                INK,
            )));
            facts = vec![
                ("排名", format!("{}   ·   第 {rank} 名", MODES[s.mode].1)),
                (
                    "MMR",
                    format!(
                        "{}   ·   偏差 ±{}",
                        num(r, "rating"),
                        num(r, "rating_deviation")
                    ),
                ),
                ("胜率", rate(r)),
                (
                    "对局",
                    format!(
                        "{} 胜   {} 负   {} 平",
                        num(r, "wins"),
                        num(r, "losses"),
                        num(r, "ties")
                    ),
                ),
                ("当前连胜", num(r, "streak").to_string()),
            ];
        }
    }
    if let Modal::History(idx) = s.modal {
        if let Some(g) = arr(&s.summary, "history").get(idx) {
            body = body.child(t(
                result_text(num(g, "outcome")),
                30.,
                720.,
                outcome_color(num(g, "outcome")),
            ));
            facts = vec![
                ("模式", mode_name(txt(g, "mode")).into()),
                ("对手", txt(g, "rival").into()),
                (
                    "职业",
                    format!(
                        "{}    /    {}",
                        hero(txt(g, "hero")),
                        hero(txt(g, "opponent_hero"))
                    ),
                ),
                ("结束原因", reason_text(txt(g, "reason")).into()),
                (
                    "结束时间",
                    format!("{}   北京时间", when(num(g, "ended_utc"))),
                ),
            ];
        }
    }
    for (k, v) in facts {
        body = body.child(
            bar()
                .w_full()
                .justify_between()
                .child(muted(k))
                .child(t(v, 15., 570., INK)),
        );
    }
    body.child(key("关闭", "detail-close-body", false, |s| {
        s.modal = Modal::None
    }))
}
