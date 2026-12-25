const HOST = "local.workbuddy_edge_switcher";
const WORKBUDDY_URL = "https://open.workbuddy.cn/";
const messages = {
  offline: "连接不上本地助手。请运行安装包里的 install.cmd，再重新打开扩展。",
  profile_policy: "此 Edge 受组织策略管理，无法为 WorkBuddy 打开独立账号窗口。",
  edge_missing: "没有找到 Microsoft Edge 程序。请安装或修复 Edge 后再试。",
  duplicate_name: "已有同名账号，请换一个备注。",
  invalid_name: "请输入 1 到 36 个字符作为账号备注。",
  missing_account: "找不到这个账号，请重新打开扩展。",
  busy: "本地助手正在处理，请稍后再试。",
  failed: "操作没有完成，请重试。",
};

const current = document.querySelector("#open-current");
const add = document.querySelector("#add-account");
const empty = document.querySelector("#empty");
const list = document.querySelector("#accounts");
const editor = document.querySelector("#account-editor");
const nameInput = document.querySelector("#account-name");
const cancel = document.querySelector("#cancel-editor");
const save = document.querySelector("#save-account");
const status = document.querySelector("#status");
let ready = false;
let editingId = null;

function showStatus(message, isError = false) {
  status.textContent = message;
  status.hidden = !message;
  status.classList.toggle("error", isError);
}

async function native(request) {
  let response;
  try {
    response = await chrome.runtime.sendNativeMessage(HOST, request);
  } catch {
    throw new Error(messages.offline);
  }

  if (!response?.ok) {
    throw new Error(messages[response?.error] ?? messages.failed);
  }
  return response;
}

function showEditor(account = null) {
  editingId = account?.id ?? null;
  nameInput.value = account?.name ?? "";
  save.textContent = account ? "保存备注" : "创建并打开";
  editor.hidden = false;
  showStatus("");
  nameInput.focus();
  nameInput.select();
}

function hideEditor() {
  editor.hidden = true;
  editingId = null;
}

function renderAccounts(accounts) {
  empty.hidden = accounts.length > 0;
  list.replaceChildren();

  for (const account of accounts) {
    const row = document.createElement("li");
    row.className = "account-row";

    const open = document.createElement("button");
    open.type = "button";
    open.className = "open-account";
    open.title = account.name;
    open.setAttribute("aria-label", `切换到 ${account.name}`);
    open.addEventListener("click", () => run(() => openAccount(account.id)));

    const initial = document.createElement("span");
    initial.className = "initial";
    initial.setAttribute("aria-hidden", "true");
    initial.textContent = Array.from(account.name)[0];

    const name = document.createElement("span");
    name.className = "account-name";
    name.textContent = account.name;

    const arrow = document.createElement("span");
    arrow.className = "arrow";
    arrow.setAttribute("aria-hidden", "true");
    arrow.textContent = "↗";
    open.append(initial, name, arrow);

    const rename = document.createElement("button");
    rename.type = "button";
    rename.className = "text-button";
    rename.textContent = "改名";
    rename.setAttribute("aria-label", `修改 ${account.name} 的备注`);
    rename.addEventListener("click", () => showEditor(account));
    row.append(open, rename);
    list.append(row);
  }
}

function setBusy(busy) {
  for (const button of document.querySelectorAll("button")) {
    button.disabled = busy || (button === add && !ready);
  }
  nameInput.disabled = busy;
}

async function run(action, pending = "正在打开账号窗口…") {
  setBusy(true);
  showStatus(pending);
  try {
    await action();
    showStatus("");
  } catch (error) {
    showStatus(error.message, true);
  } finally {
    setBusy(false);
  }
}

async function openAccount(id) {
  await native({ type: "open", id });
  window.close();
}

add.addEventListener("click", () => showEditor());
cancel.addEventListener("click", () => {
  hideEditor();
  showStatus("");
  add.focus();
});
current.addEventListener("click", () => run(async () => {
  await chrome.tabs.create({ url: WORKBUDDY_URL });
  window.close();
}));

editor.addEventListener("submit", (event) => {
  event.preventDefault();
  const name = nameInput.value.trim();
  if (!name) {
    showStatus(messages.invalid_name, true);
    nameInput.focus();
    return;
  }

  run(async () => {
    const request = editingId ? { type: "rename", id: editingId, name } : { type: "add", name };
    const result = await native(request);
    hideEditor();
    renderAccounts(result.accounts);
    setBusy(true);
    if (request.type === "add") await openAccount(result.id);
  }, editingId ? "正在保存备注…" : "正在创建账号窗口…");
});

run(async () => {
  const result = await native({ type: "list" });
  renderAccounts(result.accounts);
  ready = true;
}, "正在读取账号…");
