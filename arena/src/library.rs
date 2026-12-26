use crate::art::*;
use crate::model::{MODES, Modal, State, flag, send};
use crate::rank::search;
use crate::ui::section;
use rune::{Drag, El, Phase, ScrollSpec, TextEdit, TextStyle, Tx, col, el, row, text_input};
use std::time::Duration;

const ROW_H: f32 = 70.;

#[derive(Clone)]
pub struct DragState {
    pub id: String,
    pub title: String,
    pub from: usize,
    pub target: usize,
    pointer_y: Option<f32>,
    last_tick: f64,
    count: usize,
}

#[derive(Clone)]
pub struct Item {
    pub key: String,
    pub title: String,
    pub class: String,
    pub format: u8,
    pub main: usize,
    pub side: usize,
    pub pending: usize,
}
impl Item {
    pub fn label(&self) -> &'static str {
        match self.format {
            1 => "狂野",
            2 => "标准",
            3 => "经典",
            _ => "其他",
        }
    }
}
pub struct Book {
    pub rows: Vec<Item>,
    pub selected: String,
    pub items: Vec<String>,
    pub draft: TextEdit,
    pub mode: u8,
    pub suggested: bool,
    pub meta: String,
    pub loaded: bool,
    /// IDs ticked for batch work. Only decks still visible under the active filter are acted on.
    pub marked: Vec<String>,
    /// Live long-press reorder gesture; cleared on drop, cancel or list refresh.
    pub drag: Option<DragState>,
    // Offset, maximum and visible height of the active filtered list.
    scroll: [f32; 3],
}
impl Default for Book {
    fn default() -> Self {
        Self {
            rows: vec![],
            selected: String::new(),
            items: vec![],
            draft: TextEdit::new(""),
            mode: 0,
            suggested: false,
            meta: String::new(),
            loaded: false,
            marked: vec![],
            drag: None,
            scroll: [0.; 3],
        }
    }
}
impl Book {
    // Rune edge scrolling follows a regular drag but not its distinct long-press stream.
    // Tick only while the held pointer is at an edge, and use actual viewport offsets
    // for the destination. The ordinary click and wheel paths stay untouched.
    pub fn drag_tick(&mut self, now: f64, tx: &mut Tx) -> bool {
        let Some(drag) = self.drag.as_mut() else { return false };
        let elapsed = (now - drag.last_tick).clamp(0., 0.05) as f32;
        drag.last_tick = now;
        let Some(y) = drag.pointer_y else { return false };
        let [offset, max, height] = self.scroll;
        if height <= 0. || max <= 0. {
            return false;
        }
        let edge = 34.0_f32.min(height / 3.);
        let speed = ((y - height + edge) / edge).clamp(0., 1.) - ((edge - y) / edge).clamp(0., 1.);
        let new_target = ((offset + y) / ROW_H).floor().clamp(0., (drag.count - 1) as f32) as usize;
        let changed = drag.target != new_target;
        drag.target = new_target;
        if (speed > 0. && offset < max) || (speed < 0. && offset > 0.) {
            let next = (offset + speed * elapsed * 490.).clamp(0., max);
            if next != offset {
                tx.scroll_to_instant(format!("book-scroll-{}", self.mode), 0., next);
            }
            tx.wake_after(Duration::from_millis(16));
        }
        changed
    }

    fn pick(&mut self, id: &str) {
        if self.rows.iter().any(|d| d.key == id) {
            self.selected = id.to_string();
            self.items.clear();
            send(&format!("book-show\t{id}"));
        }
    }
    pub fn is_marked(&self, id: &str) -> bool {
        self.marked.iter().any(|x| x == id)
    }
    pub fn toggle_mark(&mut self, id: &str) {
        if let Some(i) = self.marked.iter().position(|x| x == id) {
            self.marked.remove(i);
        } else if self.rows.iter().any(|d| d.key == id) && self.marked.len() < self.rows.len() {
            self.marked.push(id.to_string());
        }
    }
    /// Tick every visible deck, or untick them all when they already are.
    pub fn toggle_all_visible(&mut self, visible: &[String]) {
        if visible.is_empty() {
            return;
        }
        if visible.iter().all(|id| self.is_marked(id)) {
            self.marked.retain(|id| !visible.contains(id));
        } else {
            for id in visible {
                if !self.is_marked(id) {
                    self.marked.push(id.clone());
                }
            }
        }
    }
    pub fn ingest(&mut self, row: &[&str]) {
        match row {
            ["book-begin", meta] => {
                self.rows.clear();
                self.items.clear();
                self.meta = (*meta).into();
                self.loaded = false;
                self.drag = None;
            }
            ["book-row", id, title, class, format, main, side, n]
                if id.len() == 64
                    && id.bytes().all(|b| b.is_ascii_hexdigit())
                    && self.rows.len() < 1000 =>
            {
                self.rows.push(Item {
                    key: (*id).into(),
                    title: (*title).into(),
                    class: (*class).into(),
                    format: format.parse().unwrap_or(0),
                    main: main.parse().unwrap_or(0),
                    side: side.parse().unwrap_or(0),
                    pending: n.parse().unwrap_or(0),
                });
            }
            ["book-end", _] => {
                self.loaded = true;
                // Discard ticks and transient state for rows that disappeared (deleted elsewhere).
                let known: Vec<String> = self.rows.iter().map(|d| d.key.clone()).collect();
                self.marked.retain(|id| known.iter().any(|k| k == id));
                self.drag = None;
                let selected = self
                    .rows
                    .iter()
                    .find(|d| d.key == self.selected)
                    .or_else(|| self.rows.first())
                    .map(|x| x.key.clone());
                if let Some(key) = selected {
                    self.pick(&key)
                } else {
                    self.selected.clear();
                }
            }
            ["book-detail", id, details] if *id == self.selected => {
                self.items = details.split('|').take(88).map(String::from).collect()
            }
            _ => {}
        }
    }
}
fn action(title: &str, command: &'static str, accent: bool) -> El {
    key(title, command, accent, move |_| send(command))
        .px(15.)
        .h(36.)
}
fn mini(label: &str, id: &str, f: impl Fn(&mut State) + 'static) -> El {
    key(label, id, false, f).h(29.).px(11.)
}
fn danger(label: &str, id: &str, f: impl Fn(&mut State) + 'static) -> El {
    active(
        bar()
            .key(id)
            .label(label)
            .role("button")
            .focusable(true)
            .h(29.)
            .px(12.)
            .radius(5.)
            .border(1., c(0xd59472))
            .fill(c(0x6d2a21))
            .hover_fill(c(0x8a352a))
            .press(c(0x51201a)),
    )
    .child(t(label, 12.5, 680., 0xffeadf))
    .on_press(move |s: &mut State, tx: &mut Tx| {
        tx.instant();
        f(s)
    })
}
fn checkbox(id: &str, title: &str, checked: bool) -> El {
    let key_id = format!("book-check-{id}");
    let mark = id.to_string();
    let box_el = active(
        el().key(key_id)
            .label(format!("选择 {title}"))
            .size(22., 22.)
            .center()
            .radius(5.)
            .border(1.5, c(if checked { AMBER } else { 0x8a6749 }))
            .fill(c(if checked { 0x57381d } else { 0x2b180f })),
    )
    .role("checkbox")
    .a11y_selected(checked)
    .hover_fill(c(0x6d482c))
    .on_press(move |s: &mut State| s.book.toggle_mark(&mark));
    if checked {
        box_el.child(glyph("check", AMBER))
    } else {
        box_el
    }
}
/// The batch strip above the deck list: doubles as the live drag status so a long-press reorder
/// never hides what is being moved or where it will land.
fn batch_strip(book: &Book, visible: &[String], marked: &[String]) -> El {
    let strip = bar()
        .w_full()
        .h(38.)
        .min_h(38.)
        .px(10.)
        .gap(7.)
        .radius(5.)
        .fill(c(0x2b180f))
        .border(1., c(0x5d3d28));
    if let Some(g) = &book.drag {
        return strip
            .child(glyph("arrow", AMBER))
            .child(t(format!("正在拖动「{}」", g.title), 13., 650., AMBER))
            .child(muted("松开保存顺序 · Esc 取消"))
            .child(fill())
            .child(t(
                format!("将移至第 {} 位", g.target + 1),
                13.,
                650.,
                GOLD,
            ));
    }
    let all = !visible.is_empty() && marked.len() == visible.len();
    let all_label = if all { "取消全选" } else { "全选当前" };
    let ids = visible.to_vec();
    let mark_all = mini(all_label, "book-mark-all", move |s: &mut State| {
        s.book.toggle_all_visible(&ids)
    });
    if marked.is_empty() {
        let mut strip = strip
            .child(el().size(6., 6.).radius(3.).fill(c(0x9b7653)))
            .child(t(
                "勾选可批量删除 / 导出  ·  长按行拖动排序",
                12.5,
                520.,
                0xd3b998,
            ))
            .child(fill());
        if !visible.is_empty() {
            strip = strip.child(mark_all);
        }
        return strip;
    }
    let export_ids = marked.to_vec();
    let delete_ids = marked.to_vec();
    strip
        .child(glyph("check", AMBER))
        .child(t(format!("已选 {} 套", marked.len()), 13., 700., AMBER))
        .child(fill())
        .child(mark_all)
        .child(mini("清空", "book-mark-clear", |s: &mut State| {
            s.book.marked.clear()
        }))
        .child(mini("导出所选", "book-export-selected", move |_| {
            send(&format!("book-export-selected\t{}", export_ids.join("\t")))
        }))
        .child(danger("删除", "book-delete-open", move |s: &mut State| {
            if !delete_ids.is_empty() {
                s.modal = Modal::DeleteDecks(delete_ids.clone());
            }
        }))
}
pub fn view(s: &State, w: f32, h: f32) -> El {
    let book = &s.book;
    let width = w - 64.;
    let right = (width * 0.39).clamp(410., 555.);
    let left = width - right - 17.;
    let ht = h - 108.;
    let heading = bar()
        .w_full()
        .h(71.)
        .gap(9.)
        .child(section("个人牌库", "LOCAL"))
        .child(t(book.rows.len().to_string(), 15., 670., AMBER))
        .child(fill())
        .child(action("粘贴代码", "book-paste", true))
        .child(action("批量导入", "book-file", false))
        .child(
            key("从游戏导入", "book-local", false, |s| {
                s.modal = Modal::ReadProfiles
            })
            .h(36.)
            .px(15.),
        )
        .child(action("导出全部", "book-export", false))
        .child(action("打开目录", "book-folder", false));
    let mut toolbar = bar().w_full().gap(4.);
    for (i, v) in ["全部", "狂野", "标准", "其他"].iter().enumerate() {
        toolbar = toolbar.child(
            tab(
                v,
                &format!("book-filter-{i}"),
                book.mode == i as u8,
                move |s| {
                    s.book.mode = i as u8;
                    s.book.marked.clear();
                    s.book.drag = None;
                },
            )
            .px(11.),
        );
    }
    let query = s.query.text.trim().to_lowercase();
    let visible: Vec<&Item> = book
        .rows
        .iter()
        .filter(|deck| {
            (book.mode == 0 || deck.format.min(3) == book.mode)
                && (query.is_empty()
                    || format!("{} {}", deck.title, deck.class)
                        .to_lowercase()
                        .contains(&query))
        })
        .collect();
    // All row gestures observe the same filtered order. Share that immutable snapshot
    // instead of allocating 1,000 copies of a 1,000-item list every frame.
    let visible_ids: std::sync::Arc<[String]> = visible.iter().map(|d| d.key.clone()).collect();
    let checked: std::collections::HashSet<_> = book.marked.iter().map(String::as_str).collect();
    let visible_marked: Vec<String> = visible
        .iter()
        .filter(|d| checked.contains(d.key.as_str()))
        .map(|d| d.key.clone())
        .collect();
    toolbar = toolbar.child(fill()).child(
        search(s, (left * 0.36).clamp(188., 275.), "套牌名 / 职业").on_edit(|s: &mut State| {
            s.book.marked.clear();
            s.book.drag = None;
            &mut s.query
        }),
    );
    let mut a = panel()
        .size(left, ht)
        .gap(10.)
        .padding(16.)
        .child(toolbar)
        .child(batch_strip(book, &visible_ids, &visible_marked))
        .child(rule());
    let mut result = col()
        .key(format!("book-scroll-{}", book.mode))
        .grow(1.)
        .min_h(0.)
        .w_full()
        .on_scroll_offset_state(|s: &mut State, pos, tx| {
            s.book.scroll = [pos.offset[1], pos.max[1], pos.viewport[1]];
            tx.live_only();
        })
        .scroll(ScrollSpec::default());
    for (index, deck) in visible.iter().enumerate() {
        let id = deck.key.clone();
        let selected = id == book.selected;
        let marked = checked.contains(id.as_str());
        let dragging = book.drag.as_ref().is_some_and(|g| g.id == id);
        let target = book
            .drag
            .as_ref()
            .is_some_and(|g| g.id != id && g.target == index);
        let color = if deck.pending > 0 { GOLD } else { AMBER };
        let bg = if target {
            0x6d431f
        } else if dragging {
            0x4e2f1c
        } else if selected {
            0x5f371c
        } else if marked {
            0x51321e
        } else if index % 2 == 0 {
            0x462b1a
        } else {
            PANEL
        };
        let mut row = active(
            bar()
                .w_full()
                .key(format!("book-item-{id}"))
                .min_h(ROW_H)
                .h(ROW_H)
                .px(13.)
                .gap(12.)
                .radius(4.)
                .fill(c(bg)),
        );
        row = if target {
            row.border(1.5, c(AMBER))
        } else if dragging {
            row.border(1., c(0xaa7b4c))
        } else {
            row
        };
        row = row
            .child(checkbox(&id, &deck.title, marked))
            .child(sigil(&deck.class, 38.))
            .child(
                col()
                    .grow(1.)
                    .min_w(0.)
                    .gap(5.)
                    .child(t(
                        &deck.title,
                        16.,
                        620.,
                        if selected || dragging || target {
                            AMBER
                        } else {
                            INK
                        },
                    ))
                    .child(muted(format!(
                        "{}    ·    {}    ·    主牌 {}   /   备选 {}",
                        deck.class,
                        deck.label(),
                        deck.main,
                        deck.side
                    ))),
            )
            .child(t(
                if deck.pending == 0 {
                    "待对战校验".to_string()
                } else {
                    format!("{} 张待支持", deck.pending)
                },
                13.,
                570.,
                color,
            ))
            .child(if dragging {
                t("拖动中", 12.5, 650., AMBER)
            } else if target {
                t("放这里", 12.5, 680., GOLD)
            } else {
                glyph("next", MUTED)
            })
            .on_press(move |s: &mut State, tx: &mut Tx| {
                tx.instant();
                s.book.pick(&id);
            });
        if visible.len() > 1 {
            let drag_id = deck.key.clone();
            let drag_title = deck.title.clone();
            let drag_from = index;
            let drag_len = visible.len();
            let drag_order = visible_ids.clone();
            row = row
                .long_press_delay(Duration::from_millis(380))
                .on_long_press_drag(move |s: &mut State, d: &mut Drag, tx: &mut Tx| match d.phase {
                    Phase::Down => {
                        if s.book.drag.is_none() {
                            s.book.drag = Some(DragState {
                                id: drag_id.clone(),
                                title: drag_title.clone(),
                                from: drag_from,
                                target: drag_from,
                                pointer_y: None,
                                last_tick: tx.clock(),
                                count: drag_len,
                            });
                            tx.instant();
                        }
                    }
                    Phase::Move => {
                        if let Some(g) = s.book.drag.as_mut() {
                            if g.id == drag_id {
                                let local = if d.y.is_finite() { d.y } else { 0. };
                                g.pointer_y = (d.x >= 0. && d.x <= d.w)
                                    .then_some(drag_from as f32 * ROW_H + local - s.book.scroll[0]);
                                let target = ((drag_from as f32 * ROW_H + local) / ROW_H)
                                    .floor()
                                    .clamp(0., (drag_len.saturating_sub(1)) as f32)
                                    as usize;
                                if target != g.target {
                                    g.target = target;
                                    tx.instant();
                                }
                            }
                        }
                    }
                    Phase::Up => {
                        let Some(g) = s.book.drag.take() else {
                            return;
                        };
                        if d.cancelled() || g.id != drag_id || g.target == g.from {
                            tx.instant();
                            return;
                        }
                        let Some(target_id) = drag_order.get(g.target) else {
                            tx.instant();
                            return;
                        };
                        let after = if g.target > g.from { "after" } else { "before" };
                        send(&format!("book-move\t{}\t{target_id}\t{after}", g.id));
                        tx.instant();
                    }
                });
        }
        result = result.child(row);
    }
    if visible.is_empty() {
        result = result.child(
            col()
                .w_full()
                .grow(1.)
                .center()
                .gap(13.)
                .child(glyph("folder", AMBER))
                .child(t(
                    if book.rows.is_empty() {
                        "从第一套牌开始"
                    } else {
                        "没有符合筛选的套牌"
                    },
                    20.,
                    650.,
                    INK,
                ))
                .child(muted("可直接粘贴一条代码，也可以选择多份文本。"))
                .child(action("选择套牌文本", "book-file", true)),
        );
    }
    let result = crate::scroll::attach(result);
    a = a
        .child(result)
        .child(rule())
        .child(muted("仅保存在本机    ·    重复代码不会覆盖已有套牌"));
    let mut b = panel().size(right, ht).padding(19.).gap(11.);
    let selected = book.rows.iter().find(|d| d.key == book.selected);
    if let Some(deck) = selected {
        let title = deck.title.clone();
        let id = deck.key.clone();
        let (useid, copyid, archiveid) = (id.clone(), id.clone(), id.clone());
        b = b
            .child(
                bar()
                    .w_full()
                    .gap(9.)
                    .child(t(&title, 19., 700., INK).grow(1.).min_w(0.))
                    .child(
                        key("改名", "rename", false, move |s| {
                            s.book.draft = TextEdit::new(title.clone());
                            s.modal = Modal::RenameDeck(id.clone())
                        })
                        .px(12.)
                        .h(31.),
                    ),
            )
            .child(muted(format!(
                "{}   /   {}   /   {} 张主牌 · {} 张备选牌",
                deck.label(),
                deck.class,
                deck.main,
                deck.side
            )))
            .child(rule());
        let mut contents = col()
            .w_full()
            .grow(1.)
            .min_h(0.)
            .key(format!("book-cards-{}", deck.key))
            .scroll(ScrollSpec::default());
        for item in &book.items {
            let side = item.starts_with("备选") || item.starts_with('[');
            contents = contents.child(
                bar().w_full().h(29.).min_h(29.).child(
                    t(
                        item,
                        13.,
                        if side { 650. } else { 470. },
                        if side { GOLD } else { 0xf5ebe0 },
                    )
                    .grow(1.)
                    .min_w(0.),
                ),
            );
        }
        let contents = crate::scroll::attach(contents);
        b = b
            .child(contents)
            .child(rule())
            .child(paragraph(
                if deck.pending > 0 {
                    format!(
                        "{} 张待支持，原因已在卡名前标出。完整代码可以复制或导出。",
                        deck.pending
                    )
                } else {
                    "选用时还会检查张数、职业、模式和房规。".into()
                },
                13.,
                if deck.pending > 0 { GOLD } else { MUTED },
            ))
            .child(
                bar()
                    .w_full()
                    .gap(9.)
                    .child(
                        key("选用套牌", "book-use", true, move |s| {
                            if !s.online() || s.in_game() {
                                s.notice("先进入游戏并登录，回大厅后选用。");
                                return;
                            }
                            if flag(&s.desk, "queued") {
                                s.notice("请先取消匹配。");
                                return;
                            }
                            s.modal = Modal::UseDeck(useid.clone())
                        })
                        .px(12.),
                    )
                    .child(
                        key("复制代码", "book-copy", false, move |_| {
                            send(&format!("book-copy\t{copyid}"))
                        })
                        .px(12.),
                    )
                    .child(fill())
                    .child(
                        key("删除", "book-archive", false, move |s| {
                            s.modal = Modal::ArchiveDeck(archiveid.clone())
                        })
                        .px(12.),
                    ),
            );
    } else {
        b = b.child(section("导入说明", "")).child(rule());
        for (heading, detail) in [
            (
                "粘贴代码",
                "使用游戏中的复制套牌功能，然后点上方的粘贴代码。",
            ),
            (
                "批量导入",
                "支持 UTF-8 文本，每行一份完整代码。上一行可用 ### 标注名称。",
            ),
            (
                "跨版本保留",
                "本机牌库和游戏副本分开保存。更换服务器或更新启动器不必重建。",
            ),
            (
                "兼容说明",
                "已收录艾泽拉斯头号通缉与黑暗帝国构筑版本。部分狂野卡牌仍待实现。",
            ),
        ] {
            b = b
                .child(t(heading, 15., 620., AMBER))
                .child(paragraph(detail, 13., 0xede0d0));
        }
    }
    col()
        .size(w, h)
        .px(32.)
        .child(heading)
        .child(row().gap(17.).child(a).child(b))
        .child(
            bar()
                .w_full()
                .h(36.)
                .gap(9.)
                .child(dot(AMBER))
                .child(muted("本机牌库不上传，进入对局时只提交已选用的合法套牌。"))
                .child(fill())
                .child(muted(if s.book.meta == "black-empire" {
                    "黑暗帝国的统治   /   37.2"
                } else {
                    "本地构筑"
                })),
        )
}
pub fn dialog(mut body: El, s: &State) -> El {
    let command = match &s.modal {
        Modal::RenameDeck(id) => {
            body = body
                .child(
                    text_input(&s.book.draft, TextStyle::new(16., 500.))
                        .single_line()
                        .key("book-title")
                        .label("套牌名称")
                        .on_edit(|s: &mut State| &mut s.book.draft)
                        .h(45.)
                        .w_full()
                        .px(12.)
                        .py(10.)
                        .fill(c(0x341c0e))
                        .color(c(INK))
                        .radius(4.),
                )
                .child(muted("保留原始代码，名称最多 48 个字符。"));
            format!("book-rename\t{id}\t{}", s.book.draft.text.trim())
        }
        Modal::ArchiveDeck(id) => {
            body = body.child(paragraph(
                "将从本机牌库删除这套牌，并在牌库目录的 archive 中保留一份可恢复副本。原始代码不变，游戏中的构筑不会受到影响。",
                15.,
                INK,
            ));
            format!("book-delete\t{id}")
        }
        Modal::DeleteDecks(ids) => {
            body = body
                .child(t(format!("从牌库删除 {} 套套牌？", ids.len()), 18., 680., INK))
                .child(paragraph(
                    "这些套牌会从当前列表移除，并各自在牌库目录的 archive 中保留可恢复副本。游戏内构筑、原始代码和其他套牌不受影响。",
                    15.,
                    INK,
                ));
            format!("book-delete\t{}", ids.join("\t"))
        }
        Modal::ReadProfiles => {
            body=body.child(paragraph("只读当前账户的新旧独立副本中已保存的直接畅玩构筑。将个人套牌合并进本机牌库，跳过重复代码和旧模板。请先在游戏中保存。",15.,INK));
            "book-local".to_string()
        }
        Modal::UseDeck(id) => {
            let card = s.book.rows.iter().find(|d| &d.key == id);
            let named = card.map_or("", |d| d.title.as_str());
            let mode = MODES[s.current_game_mode].1;
            body=body.child(t(named,17.,650.,INK)).child(paragraph(format!("当前模式为{mode}。确认后将由本地对战模块校验该套牌。若不兼容，可在「对战」页切换模式后重试。"),14.,MUTED));
            format!("book-use\t{id}")
        }
        _ => return body,
    };
    body.child(
        bar()
            .gap(12.)
            .child(key("取消", "cancel-book", false, |s| {
                s.modal = Modal::None
            }))
            .child(key("确认", "confirm-book", true, move |s| {
                if matches!(s.modal, Modal::RenameDeck(_))
                    && (s.book.draft.text.trim().is_empty()
                        || s.book.draft.text.encode_utf16().count() > 48
                        || s.book.draft.text.chars().any(char::is_control))
                {
                    s.modal = Modal::None;
                    s.notice("名称应为 1 至 48 个字符");
                    return;
                }
                if let Modal::DeleteDecks(ids) = &s.modal {
                    let ids = ids.clone();
                    s.book.marked.retain(|id| !ids.contains(id));
                }
                send(&command);
                s.modal = Modal::None;
            })),
    )
}
