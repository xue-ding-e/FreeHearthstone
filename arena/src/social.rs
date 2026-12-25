use crate::{
    art::*,
    model::*,
    rank::search,
    ui::{big_button, outcome_color, section},
};
use rune::{El, ScrollSpec, col, el, row};
const DESC: [&str; 3] = [
    "自由切磋，战绩单列",
    "使用标准卡池，单独计星",
    "开放狂野卡池，单独计星",
];
pub fn choose(s: &mut State, i: usize) {
    if !s.invite().is_empty() || s.in_game() || flag(&s.desk, "queued") {
        s.notice("已锁定本局模式，结束后可以切换。");
        return;
    }
    if s.online() {
        if i != s.current_game_mode {
            send(&format!("mode\t{}", MODES[i].0));
        }
    } else {
        s.selected_mode = Some(i);
    }
}
fn options(s: &State, w: f32) -> El {
    let mut modes = bar().gap(15.).w_full();
    for (i, (_, name)) in MODES.iter().enumerate() {
        let selected = s.selected_mode.unwrap_or(s.current_game_mode) == i;
        let accent = [0x35d5cc, 0xf4cb7f, 0xc3a4f9][i];
        let (bg, edge) = if selected {
            (0x53321c, AMBER)
        } else {
            (PANEL, LINE)
        };
        modes = modes.child(
            active(
                col()
                    .key(format!("play-mode-{i}"))
                    .w((w - 30.) / 3.)
                    .h(115.)
                    .padding(18.)
                    .gap(10.)
                    .radius(6.)
                    .border(if selected { 1.5 } else { 1. }, c(edge))
                    .fill(c(bg)),
            )
            .child(
                bar()
                    .w_full()
                    .gap(9.)
                    .child(glyph(
                        if i == 0 {
                            "friends"
                        } else if i == 1 {
                            "crown"
                        } else {
                            "swords"
                        },
                        accent,
                    ))
                    .child(t(*name, 19., 650., INK))
                    .child(fill())
                    .child(if selected {
                        glyph("check", AMBER)
                    } else {
                        el().size(20., 20.)
                    }),
            )
            .child(muted(DESC[i]))
            .on_press(move |s: &mut State| choose(s, i)),
        );
    }
    modes
}
pub fn home_modes(s: &State, w: f32, h: f32) -> El {
    let mut list = col().w_full().grow(1.).min_h(0.).gap(4.).center_y();
    for (i, (_, name)) in MODES.iter().enumerate() {
        let selected = s.selected_mode.unwrap_or(s.current_game_mode) == i;
        let accent = [AMBER, GOLD, 0xc5aeff][i];
        let icon = if i == 0 {
            "friends"
        } else if i == 1 {
            "crown"
        } else {
            "swords"
        };
        let row_h = ((h - 76.) / 3.).clamp(43., 76.);
        let mut line = active(
            bar()
                .key(format!("home-mode-{i}"))
                .w_full()
                .h(row_h)
                .px(10.)
                .radius(4.)
                .gap(16.),
        );
        line = line
            .child(
                el().size(38., 38.)
                    .radius(6.)
                    .center()
                    .fill(c(accent).alpha(0.10))
                    .child(glyph(icon, accent)),
            )
            .child(t(*name, 16., 660., INK).w(80.));
        if w > 552. {
            line = line.child(muted(DESC[i]));
        }
        line = line
            .child(fill())
            .child(t(
                if selected { "已选" } else { "选择" },
                13.,
                600.,
                if selected { AMBER } else { MUTED },
            ))
            .child(glyph("next", MUTED))
            .on_press(move |s: &mut State| {
                choose(s, i);
                s.jump(Page::Play);
            });
        list = list.child(line);
    }
    list
}
fn deck_list(s: &State, width: f32, height: f32) -> El {
    if !s.book.suggested && s.current_pick().is_none() {
        return panel()
            .size(width, height)
            .padding(22.)
            .gap(12.)
            .child(section("套牌选择", "DECKS"))
            .child(fill())
            .child(
                col()
                    .w_full()
                    .center()
                    .gap(12.)
                    .child(glyph("folder", AMBER))
                    .child(t("使用自己的套牌", 20., 680., INK))
                    .child(muted("选用本机保存的代码，或回到游戏主页按 F6 选择收藏。"))
                    .child(
                        bar()
                            .gap(12.)
                            .child(key("打开牌库", "my-library", true, |s| {
                                s.jump(Page::Library)
                            }))
                            .child(key("浏览预设", "open-presets", false, |s| {
                                s.book.suggested = true
                            })),
                    ),
            )
            .child(fill())
            .child(rule())
            .child(muted("预设仅在主动查看时展示，不会写入个人收藏。"));
    }
    let mut content = panel().size(width, height).padding(19.).gap(12.).child(
        bar()
            .w_full()
            .justify_between()
            .child(section("套牌选择", "DECKS"))
            .child(search(s, (width * 0.37).max(184.), "套牌名称 / 职业")),
    );
    let mut list = col()
        .grow(1.)
        .min_h(0.)
        .w_full()
        .key(format!("decks-{}", s.current_game_mode))
        .scroll(ScrollSpec::default());
    let filter = s.query.text.trim().to_lowercase();
    let mut count = 0;
    for d in arr(&s.desk, "decks") {
        let (hero, name) = (txt(d, "hero"), txt(d, "name"));
        if !filter.is_empty() && !format!("{hero} {name}").to_lowercase().contains(&filter) {
            continue;
        }
        count += 1;
        let i = num(d, "index");
        let selected = flag(d, "selected");
        let mode = txt(&s.desk, "mode").to_owned();
        let color = if selected { AMBER } else { 0xe3d3c1 };
        let mut line = active(
            bar()
                .w_full()
                .key(format!("deck-{i}"))
                .min_h(49.)
                .h(49.)
                .gap(13.)
                .px(12.)
                .radius(4.)
                .fill(c(if selected {
                    0x613416
                } else if count % 2 == 0 {
                    0x472b19
                } else {
                    0x3b2213
                })),
        );
        line = line
            .child(sigil(hero, 30.))
            .child(t(hero, 13., 600., color).w(77.))
            .child(
                t(name, 14., 570., if selected { AMBER } else { INK })
                    .grow(1.)
                    .min_w(0.),
            )
            .child(t(
                if selected { "已使用" } else { "选用" },
                13.,
                600.,
                color,
            ))
            .on_press(move |s: &mut State| {
                if flag(&s.desk, "available") {
                    send(&format!("deck\t{mode}\t{i}"))
                } else {
                    s.notice("请等待当前操作完成后再选择。")
                }
            });
        list = list.child(line);
    }
    if count == 0 {
        list = list.child(
            col()
                .grow(1.)
                .w_full()
                .center()
                .gap(12.)
                .child(glyph("swords", AMBER))
                .child(t(
                    if !s.online() {
                        "连接大厅后选择套牌"
                    } else if !filter.is_empty() {
                        "未找到符合条件的套牌"
                    } else {
                        "正在同步可用套牌"
                    },
                    17.,
                    570.,
                    INK,
                ))
                .child(muted("也可以在游戏主页按 F6，使用个人收藏中的套牌。")),
        );
    }
    content = content.child(list).child(rule()).child(
        active(bar().key("hide-presets").w_full().h(25.).justify_between())
            .child(muted("个人套牌保存在本机"))
            .child(t("打开牌库  →", 13., 600., AMBER))
            .on_press(|s: &mut State| {
                s.book.suggested = false;
                s.jump(Page::Library)
            }),
    );
    content
}
fn summary(s: &State, width: f32, height: f32) -> El {
    let picked = s.current_pick().map(|d| txt(d, "name"));
    let mut card = panel()
        .size(width, height)
        .padding(if height < 418. { 18. } else { 22. })
        .gap(if height < 418. { 9. } else { 13. })
        .child(section("本次约战", ""))
        .child(rule())
        .child(muted("对战模式"))
        .child(t(
            MODES[s.selected_mode.unwrap_or(s.current_game_mode)].1,
            19.,
            660.,
            INK,
        ))
        .child(muted("当前套牌"))
        .child(t(
            picked.unwrap_or("尚未选择"),
            16.,
            610.,
            if picked.is_some() { AMBER } else { MUTED },
        ))
        .child(fill());
    if !s.online() {
        card = card.child(big_button(s, width - 46.));
    } else {
        if flag(&s.desk, "queued") {
            card = card
                .child(t("正在寻找同模式对手", 15., 620., AMBER))
                .child(muted("最长等待 3 分钟，匹配后需确认。"))
                .child(
                    key("取消匹配", "queue-stop", false, |s| {
                        send(&format!("queue\t{}\tleave", txt(&s.desk, "mode")))
                    })
                    .w_full(),
                );
        } else if !s.invite().is_empty() {
            card = card.child(
                key("查看约战", "view-invite", true, |s| {
                    s.jump(Page::Friends)
                })
                .w_full(),
            );
        } else if !txt(&s.desk, "profile").is_empty() {
            card = card
                .child(
                    key("邀请好友", "select-rival", true, |s| {
                        s.jump(Page::Friends)
                    })
                    .w_full(),
                )
                .child(
                    key("恢复默认规则", "default-rule", false, |_| {
                        send("rules\tdefault")
                    })
                    .w_full(),
                )
                .child(muted(if flag(&s.desk, "counts_for_rank") {
                    "好友约战 · 本局计分"
                } else {
                    "好友约战 · 本局不计分"
                }));
        } else {
            card = card
                .child(
                    key("快速匹配", "queue-start", true, |s| {
                        if s.current_pick().is_none() {
                            s.notice("请先在左侧选用一套牌");
                            return;
                        }
                        if flag(&s.desk, "available") {
                            send(&format!("queue\t{}\tjoin", txt(&s.desk, "mode")));
                        }
                    })
                    .w_full(),
                )
                .child(
                    key("邀请好友", "select-rival", false, |s| {
                        s.jump(Page::Friends)
                    })
                    .w_full(),
                );
        }
        card = card.child(key("返回游戏", "play-game", false, |_| send("game")).w_full());
    }
    card
}
fn room_options(s: &State) -> El {
    if !s.online() {
        return muted("可预选模式，登录后生效");
    }
    let mode = txt(&s.desk, "mode");
    let profiles: Vec<_> = arr(&s.summary, "profiles")
        .iter()
        .filter(|p| arr(p, "modes").iter().any(|m| m.as_str() == Some(mode)))
        .collect();
    let selected = txt(&s.desk, "profile");
    if profiles.is_empty() || !s.invite().is_empty() || flag(&s.desk, "queued") {
        return muted(if selected.is_empty() {
            "套牌及模式与当前联机会话同步"
        } else {
            txt(&s.desk, "policy_title")
        });
    }
    let next = if selected.is_empty() {
        profiles.first()
    } else {
        profiles
            .iter()
            .position(|p| txt(p, "id") == selected)
            .and_then(|i| profiles.get(i + 1))
    };
    let choice = next.map_or("default", |p| txt(p, "id")).to_owned();
    let title = if selected.is_empty() {
        "默认规则"
    } else {
        txt(&s.desk, "policy_title")
    };
    bar()
        .gap(10.)
        .child(muted("好友房规"))
        .child(
            key(
                &format!("{title}   ▸"),
                "swap-rule",
                !selected.is_empty(),
                move |_| send(&format!("rules\t{choice}")),
            )
            .h(33.),
        )
        .child(
            active(
                el().key("reload-rules")
                    .label("刷新可用规则")
                    .size(34., 32.)
                    .center(),
            )
            .child(glyph("refresh", MUTED))
            .on_press(|_: &mut State| send("refresh")),
        )
}
pub fn play(s: &State, w: f32, h: f32) -> El {
    if s.in_game() {
        return battle(s, w, h);
    }
    let width = w - 72.;
    let side = (width * 0.28).clamp(278., 361.);
    let ht = h - 210.;
    col()
        .size(w, h)
        .px(36.)
        .child(
            bar()
                .w_full()
                .h(57.)
                .justify_between()
                .child(section("选择模式", "GAME MODE"))
                .child(room_options(s)),
        )
        .child(options(s, width))
        .child(el().h(17.))
        .child(
            row()
                .gap(17.)
                .w_full()
                .child(deck_list(s, width - side - 17., ht))
                .child(summary(s, side, ht)),
        )
}
fn battle(s: &State, w: f32, h: f32) -> El {
    let result = num(&s.desk, "outcome");
    let ended = s.stage() == "finished";
    let heading = match s.stage() {
        "finished" => result_text(result),
        "ready" => "棋盘已就绪",
        "waiting" => "双方已准备",
        _ => "对战进行中",
    };
    let accent = if ended { outcome_color(result) } else { AMBER };
    let mut p = panel()
        .size(728., (h - 48.).min(592.))
        .padding(28.)
        .center()
        .gap(15.)
        .child(t("SOLOSTONE     /     MATCH", 12., 700., accent))
        .child(t(
            heading,
            39.,
            780.,
            if ended && result == 1 { GOLD } else { INK },
        ))
        .child(t(
            format!(
                "{}    ·    {} 回合{}",
                mode_name(txt(&s.desk, "mode")),
                num(&s.desk, "turn"),
                if num(&s.desk, "seconds") > 0 {
                    format!("    ·    剩余 {} 秒", num(&s.desk, "seconds"))
                } else {
                    String::new()
                }
            ),
            15.,
            520.,
            MUTED,
        ))
        .child(
            bar()
                .gap(16.)
                .child(
                    col()
                        .w(184.)
                        .gap(10.)
                        .center()
                        .child(sigil(s.me(), 59.))
                        .child(t(s.me(), 17., 620., INK)),
                )
                .child(engraving(188., 138.))
                .child(
                    col()
                        .w(184.)
                        .gap(10.)
                        .center()
                        .child(sigil(txt(&s.desk, "opponent"), 59.))
                        .child(t(txt(&s.desk, "opponent"), 17., 620., INK)),
                ),
        )
        .child(rule());
    if !txt(&s.desk, "problem").is_empty() {
        p = p.child(t(txt(&s.desk, "problem"), 15., 620., RED));
    }
    p = p
        .child(t(
            if ended {
                format!(
                    "{}    ·    返回大厅后同步最新战绩，游戏将保持运行",
                    reason_text(txt(&s.desk, "reason"))
                )
            } else if s.stage() == "ready" {
                "返回游戏，在主页按 F10 进入棋盘。".into()
            } else {
                "游戏运行期间对战平台保持连接。".into()
            },
            15.,
            520.,
            0xf5ede4,
        ))
        .child(if ended {
            bar()
                .gap(14.)
                .child(key("返回游戏", "back-to-board", false, |_| send("game")).h(45.))
                .child(
                    key("继续约战", "post-match", true, |s| {
                        let token = txt(&s.desk, "result_action");
                        if token.len() == 32 {
                            send(&format!("again\t{token}"))
                        } else {
                            s.notice("请在游戏内点击继续约战。")
                        }
                    })
                    .h(45.)
                    .w(162.),
                )
        } else {
            big_button(s, 215.)
        });
    col().size(w, h).center().child(p)
}
fn tag(id: &str) -> String {
    id.chars()
        .rev()
        .take(6)
        .collect::<String>()
        .chars()
        .rev()
        .collect()
}
pub fn friends(s: &State, w: f32, h: f32) -> El {
    let width = w - 72.;
    let side = (width * 0.34).clamp(330., 438.);
    let ht = h - 98.;
    let roster = arr(&s.desk, "roster");
    let q = s.query.text.trim().to_lowercase();
    let mut data: Vec<_> = roster
        .iter()
        .filter(|p| {
            (!s.fav_only || flag(p, "favorite"))
                && (q.is_empty()
                    || txt(p, "name").to_lowercase().contains(&q)
                    || txt(p, "id").contains(&q))
        })
        .collect();
    data.sort_by_key(|p| (!flag(p, "online"), !flag(p, "favorite"), flag(p, "busy")));
    let mut list = col()
        .w_full()
        .min_h(0.)
        .grow(1.)
        .scroll(ScrollSpec::default())
        .key("roster-list");
    let person = data
        .iter()
        .find(|p| txt(p, "id") == s.chosen)
        .copied()
        .or_else(|| data.first().copied());
    if data.is_empty() {
        list = list.child(
            col()
                .grow(1.)
                .w_full()
                .center()
                .gap(13.)
                .child(glyph("friends", AMBER))
                .child(t(
                    if !s.online() {
                        "登录后查看同服玩家"
                    } else if q.is_empty() {
                        "没有符合条件的玩家"
                    } else {
                        "未找到玩家"
                    },
                    18.,
                    630.,
                    INK,
                ))
                .child(muted("双方使用同一测试服，游戏启动后各自登录。")),
        );
    }
    for p in data {
        let name = txt(p, "name");
        let id = txt(p, "id").to_owned();
        let (label, fg) = if !flag(p, "online") {
            ("离线", MUTED)
        } else if flag(p, "busy") {
            ("对战中", GOLD)
        } else {
            ("空闲", AMBER)
        };
        let selected = person.map(|p| txt(p, "id")) == Some(id.as_str());
        let pick = id.clone();
        list = list.child(
            active(
                bar()
                    .key(format!("person-{id}"))
                    .min_h(64.)
                    .h(64.)
                    .w_full()
                    .radius(4.)
                    .gap(15.)
                    .px(14.)
                    .fill(c(if selected { 0x60371c } else { PANEL })),
            )
            .child(sigil(name, 38.))
            .child(t(name, 16., 610., INK).grow(1.).min_w(0.))
            .child(muted(format!("#{}", tag(&id))))
            .child(dot(fg))
            .child(t(label, 14., 520., fg).w(62.))
            .child(glyph(
                "star",
                if flag(p, "favorite") { GOLD } else { 0x906d51 },
            ))
            .on_press(move |s: &mut State| s.chosen = pick.clone()),
        );
    }
    let mut actions = panel().size(side, ht).padding(23.).gap(14.);
    if flag(&s.desk, "queued") {
        actions = actions
            .child(section("快速匹配", ""))
            .child(t("正在寻找对手", 20., 680., AMBER))
            .child(muted("匹配期间不能同时邀请好友。"))
            .child(fill())
            .child(key("查看匹配", "current-queue", true, |s| {
                s.jump(Page::Play)
            }));
    } else if s.in_game() {
        actions = actions
            .child(section("对局状态", ""))
            .child(t(s.running_label(), 20., 680., AMBER))
            .child(muted("本局结束后就能重新约战。"))
            .child(fill())
            .child(key("查看本局", "current", true, |s| s.jump(Page::Play)));
    } else if !s.invite().is_empty() {
        let new = flag(&s.desk, "incoming");
        let assigned = flag(&s.desk, "assigned");
        actions = actions
            .child(section(
                if assigned {
                    if new { "匹配成功" } else { "已准备" }
                } else if new {
                    "收到好友约战"
                } else {
                    "已发出约战"
                },
                "INVITE",
            ))
            .child(t(txt(&s.desk, "opponent"), 22., 660., GOLD))
            .child(muted(mode_name(txt(&s.desk, "mode"))))
            .child(rule());
        if new {
            actions = actions
                .child(t(
                    s.current_pick().map_or("请先选择套牌", |v| txt(v, "name")),
                    16.,
                    570.,
                    INK,
                ))
                .child(key("选用套牌", "pick-reply", false, |s| {
                    s.jump(Page::Play)
                }))
                .child(fill())
                .child(
                    key(
                        if assigned {
                            "确认准备"
                        } else {
                            "接受约战"
                        },
                        "accept",
                        true,
                        |s| {
                            if s.current_pick().is_none() {
                                s.jump(Page::Play);
                                s.notice("先为本次邀请选一套牌");
                                return;
                            }
                            s.modal = Modal::Answer(s.invite().into(), true)
                        },
                    )
                    .w_full(),
                );
        } else {
            actions = actions.child(muted("等待对方确认后进入棋盘")).child(fill());
        }
        actions = actions.child(
            key(
                if new { "拒绝邀请" } else { "撤回邀请" },
                "decline",
                false,
                |s| s.modal = Modal::Answer(s.invite().into(), false),
            )
            .w_full(),
        );
    } else if let Some(p) = person {
        let id = txt(p, "id").to_owned();
        let key_id = id.clone();
        let name = txt(p, "name").to_owned();
        let fav = flag(p, "favorite");
        let can = flag(p, "online") && !flag(p, "busy") && flag(&s.desk, "available");
        actions = actions
            .child(
                bar().gap(15.).child(sigil(&name, 54.)).child(
                    col()
                        .min_w(0.)
                        .grow(1.)
                        .gap(5.)
                        .child(t(&name, 20., 660., INK))
                        .child(muted(format!("#{}", tag(&id)))),
                ),
            )
            .child(
                key(
                    if fav { "取消收藏" } else { "收藏好友" },
                    "favorite",
                    false,
                    move |_| send(&format!("favorite\t{key_id}")),
                )
                .w_full(),
            )
            .child(rule())
            .child(t(mode_name(txt(&s.desk, "mode")), 16., 620., INK))
            .child(t(
                s.current_pick().map_or("尚未选择套牌", |d| txt(d, "name")),
                14.,
                560.,
                MUTED,
            ))
            .child(fill())
            .child(
                key("选择模式和套牌", "friend-deck", false, |s| {
                    s.jump(Page::Play)
                })
                .w_full(),
            )
            .child(
                key(
                    if can {
                        "发起约战"
                    } else {
                        "暂不可约战"
                    },
                    "challenge",
                    can,
                    move |s| {
                        if !can {
                            s.notice("好友不在线或正在对战");
                            return;
                        }
                        let Some(d) = s.current_pick() else {
                            s.jump(Page::Play);
                            s.notice("发起约战之前，请先选用一套牌");
                            return;
                        };
                        s.modal = Modal::Challenge(
                            id.clone(),
                            name.clone(),
                            txt(&s.desk, "mode").to_owned(),
                            num(d, "index"),
                        );
                    },
                )
                .w_full(),
            );
    } else {
        actions = actions
            .child(section("好友约战", ""))
            .child(muted("在游戏和桌面端共享同一份在线列表。"))
            .child(fill())
            .child(if s.online() {
                key("刷新列表", "roster-again", true, |_| send("refresh")).w_full()
            } else {
                big_button(s, side - 48.)
            });
    }
    let top = bar()
        .w_full()
        .h(74.)
        .gap(6.)
        .child(section("好友中心", "FRIENDS"))
        .child(fill())
        .child(tab("全部玩家", "everyone", !s.fav_only, |s| {
            s.fav_only = false
        }))
        .child(tab("我的收藏", "favorites", s.fav_only, |s| {
            s.fav_only = true
        }))
        .child(el().w(10.))
        .child(search(s, 222., "昵称 / 玩家编号"))
        .child(
            active(el().size(38., 34.).center().key("reload-friends"))
                .child(glyph("refresh", MUTED))
                .on_press(|s: &mut State| {
                    if s.online() {
                        send("refresh")
                    } else {
                        s.notice("登录后即可刷新好友")
                    }
                }),
        );
    col().size(w, h).px(36.).child(top).child(
        row()
            .gap(17.)
            .child(
                panel()
                    .size(width - side - 17., ht)
                    .padding(12.)
                    .child(list),
            )
            .child(actions),
    )
}
pub fn answer(body: El, s: &State) -> El {
    let (title, cmd) = match &s.modal {
        Modal::Challenge(id, name, mode, i) => (
            format!("邀请 {name} 进行{}？", mode_name(mode)),
            format!(
                "invite\t{id}\t{mode}\t{i}\t{}",
                if txt(&s.desk, "profile").is_empty() {
                    "default"
                } else {
                    txt(&s.desk, "profile")
                }
            ),
        ),
        Modal::Answer(offer, accept) => (
            if *accept {
                format!("接受 {} 的邀请并开局？", txt(&s.desk, "opponent"))
            } else {
                "确认结束本次约战邀请？".into()
            },
            format!("answer\t{offer}\t{}", if *accept { "yes" } else { "no" }),
        ),
        _ => return body,
    };
    body.child(t(title, 17., 640., INK))
        .child(t(txt(&s.desk, "policy_title"), 15., 630., GOLD))
        .child(muted(
            s.current_pick().map_or("等待对方确认", |p| txt(p, "name")),
        ))
        .child(
            bar()
                .gap(12.)
                .child(key("取消", "cancel-offer", false, |s| {
                    s.modal = Modal::None
                }))
                .child(key("确认", "confirm-offer", true, move |s| {
                    send(&cmd);
                    s.modal = Modal::None;
                })),
        )
}
