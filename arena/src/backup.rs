//! Local configuration and data backup. The launcher owns files, validation and restore;
//! this module only presents selectable items and never sends an archive path.
use crate::art::*;
use crate::model::{State, send};
use rune::{El, ScrollSpec, col, el};

const ITEMS: [(&str, &str, &str); 7] = [
    (
        "platform",
        "平台配置",
        "连接方式、棋盘公钥、自动更新与本机 AI 接口",
    ),
    (
        "saves",
        "游戏存档与整体进度",
        "全解锁档、原版进度档、个人存档与自动备份",
    ),
    (
        "decks",
        "个人牌库",
        "个人套牌、归档原码与改名记录",
    ),
    (
        "host-rules",
        "本地主机房规",
        "做主机时保存的禁卡、禁职业、禁套牌与禁选方式",
    ),
    (
        "match-notes",
        "联系人、席位与界面布局",
        "昵称与好友收藏、本机席位、面板布局",
    ),
    (
        "match-decks",
        "本地对战草稿套牌",
        "房规编辑器保存的草稿与归档套牌",
    ),
    (
        "receipts",
        "本机对局回执",
        "已完成对局的公开摘要，仅保存在本机",
    ),
];

#[derive(Clone)]
pub struct Entry {
    pub key: String,
    pub title: &'static str,
    pub hint: &'static str,
    pub available: bool,
    pub files: u32,
    pub bytes: u64,
    pub selected: bool,
}

impl Entry {
    fn from_meta((key, title, hint): (&'static str, &'static str, &'static str)) -> Self {
        Self {
            key: key.into(),
            title,
            hint,
            available: false,
            files: 0,
            bytes: 0,
            selected: false,
        }
    }
    fn summary(&self) -> String {
        if !self.available {
            return "本机暂无数据".into();
        }
        format!("{} 个文件 · {}", self.files, size(self.bytes))
    }
}

pub struct Backup {
    pub items: Vec<Entry>,
    pub archive_items: Vec<Entry>,
    pub preview: bool,
    pub archive_name: String,
    pub archive_created: String,
    pub archive_files: u32,
    pub archive_bytes: u64,
    pub busy: bool,
    pub message: String,
    pub error: bool,
}

impl Default for Backup {
    fn default() -> Self {
        Self {
            items: ITEMS.iter().map(|row| Entry::from_meta(*row)).collect(),
            archive_items: vec![],
            preview: false,
            archive_name: String::new(),
            archive_created: String::new(),
            archive_files: 0,
            archive_bytes: 0,
            busy: false,
            message: String::new(),
            error: false,
        }
    }
}

fn size(bytes: u64) -> String {
    if bytes < 1024 {
        format!("{bytes} B")
    } else if bytes < 1024 * 1024 {
        format!("{:.1} KiB", bytes as f64 / 1024.)
    } else {
        format!("{:.1} MiB", bytes as f64 / (1024. * 1024.))
    }
}

impl Backup {
    pub fn open(&mut self) {
        self.preview = false;
        self.archive_items.clear();
        self.message.clear();
        self.error = false;
        self.busy = true;
        for item in &mut self.items {
            item.available = false;
            item.files = 0;
            item.bytes = 0;
            item.selected = false;
        }
        send("backup-scan");
    }
    pub fn close(&mut self) {
        self.preview = false;
        self.archive_items.clear();
        self.message.clear();
        self.error = false;
        self.busy = false;
        send("backup-close");
    }
    pub fn cancel_import(&mut self) {
        self.preview = false;
        self.archive_items.clear();
        self.message.clear();
        self.error = false;
        self.busy = false;
        send("backup-close");
    }
    pub fn toggle(&mut self, key: &str) {
        if self.busy {
            return;
        }
        let list = if self.preview {
            &mut self.archive_items
        } else {
            &mut self.items
        };
        if let Some(item) = list.iter_mut().find(|item| item.key == key) {
            if item.available {
                item.selected = !item.selected;
            }
        }
    }
    pub fn selected_csv(&self) -> String {
        let list = if self.preview {
            &self.archive_items
        } else {
            &self.items
        };
        list.iter()
            .filter(|item| item.available && item.selected)
            .map(|item| item.key.as_str())
            .collect::<Vec<_>>()
            .join(",")
    }
    fn refresh(&mut self, key: &str, files: u32, bytes: u64) {
        if let Some(item) = self.items.iter_mut().find(|item| item.key == key) {
            item.files = files;
            item.bytes = bytes;
            item.available = files > 0;
        }
    }
}

pub fn open(s: &mut State) {
    s.modal = crate::model::Modal::Backup;
    s.backup.open();
}

pub fn event(s: &mut State, p: &[&str]) {
    let f = |i: usize| p.get(i).copied().unwrap_or("");
    match f(0) {
        "backup-item" => {
            let files = f(2).parse::<u32>().unwrap_or(0);
            let bytes = f(3).parse::<u64>().unwrap_or(0);
            s.backup.refresh(f(1), files, bytes);
        }
        "backup-scan-done" => {
            s.backup.busy = false;
            // A fresh scan always describes the current machine. The archive selection is
            // separate while a preview is open, so refreshing this list cannot alter it.
            for item in &mut s.backup.items {
                item.selected = item.available;
            }
        }
        "backup-preview-begin" => {
            s.backup.preview = true;
            s.backup.archive_items.clear();
            s.backup.archive_name = f(1).chars().take(120).collect();
            s.backup.archive_created = f(2).chars().take(32).collect();
            s.backup.archive_files = f(3).parse::<u32>().unwrap_or(0);
            s.backup.archive_bytes = f(4).parse::<u64>().unwrap_or(0);
            s.backup.busy = false;
            s.backup.message.clear();
            s.backup.error = false;
        }
        "backup-archive-item" if s.backup.preview => {
            let files = f(2).parse::<u32>().unwrap_or(0);
            let bytes = f(3).parse::<u64>().unwrap_or(0);
            if let Some(meta) = ITEMS.iter().find(|row| row.0 == f(1)) {
                let mut item = Entry::from_meta(*meta);
                item.files = files;
                item.bytes = bytes;
                item.available = files > 0;
                item.selected = item.available;
                if item.available {
                    s.backup.archive_items.push(item);
                }
            }
        }
        "backup-preview-done" => {
            s.backup.busy = false;
        }
        "backup-result" => {
            s.backup.busy = false;
            s.backup.error = f(1) != "ok";
            s.backup.message = f(2).chars().take(420).collect();
            if !s.backup.error && s.backup.preview {
                s.backup.preview = false;
                s.backup.archive_items.clear();
            }
        }
        "backup-idle" => s.backup.busy = false,
        _ => {}
    }
}

fn checkbox(selected: bool, available: bool) -> El {
    let mut box_el = el()
        .size(20., 20.)
        .radius(4.)
        .center()
        .fill(c(if selected && available {
            0xffd472
        } else if available {
            0x2a1810
        } else {
            0x332116
        }))
        .border(
            1.,
            c(if selected && available {
                0xffe5a3
            } else if available {
                0x9c6c43
            } else {
                0x5d412e
            }),
        );
    if selected && available {
        box_el = box_el.child(glyph("check", 0x3a1e09));
    }
    box_el
}

fn item_row(item: &Entry) -> El {
    let key = item.key.clone();
    let press_key = key.clone();
    let row_el = bar()
        .w_full()
        .h(48.)
        .min_h(48.)
        .px(11.)
        .gap(10.)
        .radius(4.)
        .key(format!("backup-row-{key}"))
        .label(format!("{} {}", item.title, item.summary()))
        .fill(c(if item.selected {
            0x52301c
        } else {
            0x2d1a11
        }))
        .border(
            1.,
            c(if item.selected {
                0xb9874e
            } else {
                0x5c3a26
            }),
        )
        .child(checkbox(item.selected, item.available))
        .child(
            col()
                .grow(1.)
                .min_w(0.)
                .gap(2.)
                .child(t(
                    item.title,
                    14.,
                    650.,
                    if item.available { INK } else { MUTED },
                ))
                .child(t(item.hint, 12., 450., MUTED)),
        )
        .child(t(
            item.summary(),
            12.,
            560.,
            if item.available { AMBER } else { MUTED },
        ));
    if item.available {
        active(row_el).on_press(move |s: &mut State| {
            s.backup.toggle(&press_key);
        })
    } else {
        row_el
    }
}

fn error_bar(text: &str) -> El {
    bar()
        .w_full()
        .px(10.)
        .py(7.)
        .gap(8.)
        .radius(4.)
        .fill(c(0x4a2119))
        .border(1., c(0xa85240))
        .child(t(text, 13., 520., RED))
}

pub fn modal(mut body: El, s: &State) -> El {
    let b = &s.backup;
    if b.preview {
        body = body
            .child(
                bar()
                    .w_full()
                    .gap(8.)
                    .child(t("已校验备份", 14., 650., GOLD))
                    .child(
                        t(&b.archive_name, 14., 600., INK)
                            .grow(1.)
                            .min_w(0.),
                    )
                    .child(t(&b.archive_created, 12., 480., MUTED)),
            )
            .child(paragraph(
                "勾选要恢复的项目。导入会先自动备份当前所选项目的本机数据，再用备份整体替换；未勾选的项目不会改动。",
                13.,
                INK,
            ));
    } else {
        body = body
            .child(paragraph(
                "选择一个或多个本机项目导出为备份文件；导入时可再从备份中只恢复其中一部分。",
                14.,
                INK,
            ))
            .child(muted("不含玩家码、邀请、设备私钥、日志或游戏程序。游戏运行时只能查看。"));
    }
    let list: &[Entry] = if b.preview {
        &b.archive_items
    } else {
        &b.items
    };
    let mut items = col()
        .w_full()
        .gap(4.)
        .key("backup-list")
        .max_h(364.)
        .min_h(0.)
        .scroll(ScrollSpec::default());
    for item in list {
        items = items.child(item_row(item));
    }
    if list.is_empty() && b.busy {
        items = items.child(
            bar()
                .w_full()
                .h(96.)
                .center()
                .child(muted("正在读取本机数据…")),
        );
    }
    let items = crate::scroll::attach(items);
    body = body.child(items);
    if b.preview {
        body = body.child(muted(format!(
            "备份共 {} 个文件 · {}。导入完成后，旧数据会保留在 Backups 目录。",
            b.archive_files,
            size(b.archive_bytes)
        )));
    }
    if b.busy {
        body = body.child(muted("正在读取并校验，请稍候…"));
    } else if !b.message.is_empty() {
        body = body.child(if b.error {
            error_bar(&b.message)
        } else {
            paragraph(&b.message, 13., AMBER)
        });
    }
    let busy = b.busy;
    let locked = s.busy || s.live || s.local_game;
    if locked {
        body = body.child(paragraph(
            "检测到游戏正在运行。现在只能查看；请正常退出游戏后再导出或导入，避免读到写入一半的存档。",
            13.,
            GOLD,
        ));
    }
    let mut actions = bar().w_full().gap(10.);
    if b.preview {
        actions = actions.child(key("返回项目列表", "backup-import-cancel", false, |s| {
            s.backup.cancel_import();
        }));
        actions = actions.child(fill()).child(key(
            if busy { "正在导入…" } else { "导入所选并覆盖" },
            "backup-import-apply",
            true,
            move |s| {
                if s.backup.busy {
                    return;
                }
                if locked {
                    s.backup.error = true;
                    s.backup.message = "请先正常退出游戏，再导入本地数据。".into();
                    return;
                }
                let csv = s.backup.selected_csv();
                if csv.is_empty() {
                    s.backup.error = true;
                    s.backup.message = "请至少选择一项要恢复的内容。".into();
                    return;
                }
                s.backup.busy = true;
                s.backup.message.clear();
                s.backup.error = false;
                send(&format!("backup-import-apply\t{csv}"));
            },
        ));
    } else {
        actions = actions
            .child(key("从备份导入…", "backup-import-open", false, move |s| {
                if s.backup.busy {
                    return;
                }
                if locked {
                    s.backup.error = true;
                    s.backup.message = "请先正常退出游戏，再导入本地数据。".into();
                    return;
                }
                s.backup.busy = true;
                s.backup.message.clear();
                s.backup.error = false;
                send("backup-import-open");
            }))
            .child(fill())
            .child(key(
                if busy { "正在导出…" } else { "导出所选" },
                "backup-export",
                true,
                move |s| {
                    if s.backup.busy {
                        return;
                    }
                    if locked {
                        s.backup.error = true;
                        s.backup.message = "请先正常退出游戏，再导出本地数据。".into();
                        return;
                    }
                    let csv = s.backup.selected_csv();
                    if csv.is_empty() {
                        s.backup.error = true;
                        s.backup.message = "请至少选择一项要导出的内容。".into();
                        return;
                    }
                    s.backup.busy = true;
                    s.backup.message.clear();
                    s.backup.error = false;
                    send(&format!("backup-export\t{csv}"));
                },
            ));
    }
    body.child(actions)
}
