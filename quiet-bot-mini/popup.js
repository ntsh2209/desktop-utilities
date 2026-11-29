import { controlPlayer } from "./player.js";

const youtube = "https://www.youtube.com/";
const element = (id) => document.getElementById(id);
const title = element("title");
const status = element("status");
const thumbnail = element("thumbnail");
const transport = element("transport");
const seek = element("seek");
const tabPicker = element("tabs");
const notice = element("notice");

let selectedId = null;
let busy = false;
const queuedActions = [];
let dragging = false;
let optionsKey = "";
let emptyLinkId = null;
let currentThumbnail = "";

async function readPlayer(tabId, action = "status", value = null) {
  try {
    const [result] = await chrome.scripting.executeScript({
      target: { tabId },
      func: controlPlayer,
      args: [action, value]
    });
    return result?.result || null;
  } catch {
    return null;
  }
}

function formatTime(total) {
  const seconds = Math.max(0, total);
  const two = (value) => String(value).padStart(2, "0");
  const short = Math.floor(seconds / 60) % 60 + ":" + two(seconds % 60);
  return seconds >= 3600 ? Math.floor(seconds / 3600) + ":" + short.padStart(5, "0") : short;
}

function setStatus(value) {
  if (status.textContent !== value) status.textContent = value;
}

function setButtonLabel(id, label) {
  const button = element(id);
  button.title = label;
  button.setAttribute("aria-label", label);
}

function showNotice(message = "") {
  notice.textContent = message;
  notice.hidden = !message;
}

function showThumbnail(videoId = "") {
  if (videoId === currentThumbnail) return;
  currentThumbnail = videoId;
  thumbnail.hidden = true;
  if (videoId) thumbnail.src = "https://i.ytimg.com/vi/" + videoId + "/mqdefault.jpg";
  else thumbnail.removeAttribute("src");
}

function showPlayer(state) {
  transport.hidden = false;
  element("open").hidden = true;
  title.textContent = state.title;
  title.title = state.title;
  setStatus(state.ad ? "Ad playing" : state.playing ? "Now playing" : "Paused");
  showThumbnail(state.videoId);
  seek.disabled = !state.canSeek;
  seek.max = state.duration ?? 0;
  if (!dragging) {
    seek.value = state.position;
    element("elapsed").textContent = formatTime(state.position);
  }
  element("duration").textContent = state.duration === null ? "Live" : formatTime(state.duration);
  setButtonLabel("toggle", state.playing ? "Pause" : "Play");
  element("play-glyph").className = "glyph " + (state.playing ? "pause" : "play");
  element("next").disabled = !state.canNext;
  element("previous").disabled = !state.canPrevious && !state.canSeek;
  setButtonLabel("previous", state.canPrevious ? "Previous video" : "Restart video");
  setButtonLabel("mute", state.muted ? "Unmute" : "Mute");
  element("speaker-glyph").classList.toggle("muted", state.muted);
}

function showEmpty(message, tab = null) {
  emptyLinkId = tab?.id ?? null;
  transport.hidden = true;
  showThumbnail();
  setStatus("Waiting for a video");
  title.textContent = message;
  title.removeAttribute("title");
  element("open").textContent = tab ? "Go to YouTube tab" : "Open YouTube";
  element("open").hidden = false;
}

function updateTabPicker(players) {
  element("tab-row").hidden = players.length < 2;
  const nextKey = JSON.stringify(players.map(({ tab, state }) => [tab.id, state.title]));
  if (nextKey !== optionsKey) {
    optionsKey = nextKey;
    tabPicker.replaceChildren(...players.map(({ tab, state }) => new Option(state.title, tab.id)));
  }
  tabPicker.value = selectedId ?? "";
}

async function refresh() {
  const [tabs, [activeTab]] = await Promise.all([
    chrome.tabs.query({ url: youtube + "*" }),
    chrome.tabs.query({ active: true, currentWindow: true })
  ]);
  const watchTabs = tabs.filter((tab) => !tab.discarded && !tab.frozen && tab.url &&
    new URL(tab.url).pathname === "/watch");
  const players = (await Promise.all(watchTabs.map(async (tab) => ({
    tab, state: await readPlayer(tab.id)
  })))).filter(({ state }) => state);
  const selected = players.find(({ tab }) => tab.id === selectedId) ||
    players.find(({ tab }) => tab.id === activeTab?.id) ||
    players.find(({ state }) => state.playing) ||
    players[0];
  selectedId = selected?.tab.id ?? null;
  updateTabPicker(players);
  if (selected) showPlayer(selected.state);
  else showEmpty(tabs.length ? "Start a video on YouTube" : "No YouTube tab open", tabs[0]);
}

async function run(action = null, value = null, tabId = selectedId) {
  if (busy) {
    if (action && tabId !== null) queuedActions.push([action, value, tabId]);
    return;
  }
  busy = true;
  try {
    if (action && tabId !== null) {
      showNotice();
      const state = await readPlayer(tabId, action, value);
      if (state && selectedId === tabId) {
        showPlayer(state);
        showNotice(state.error);
        return;
      }
      if (!state && selectedId === tabId) {
        showNotice("The player is unavailable. Open its YouTube tab to check it.");
      }
    }
    await refresh();
  } catch {
    showNotice("Chrome couldn’t check the YouTube tabs. Try reopening the popup.");
  } finally {
    busy = false;
    if (queuedActions.length) run(...queuedActions.shift());
  }
}

thumbnail.addEventListener("load", () => { thumbnail.hidden = false; });
thumbnail.addEventListener("error", () => { thumbnail.hidden = true; });
element("open").addEventListener("click", async () => {
  try {
    if (emptyLinkId === null) {
      await chrome.tabs.create({ url: youtube });
      return;
    }
    const tab = await chrome.tabs.update(emptyLinkId, { active: true });
    if (tab) await chrome.windows.update(tab.windowId, { focused: true });
  } catch {
    run();
  }
});
tabPicker.addEventListener("change", () => {
  selectedId = Number(tabPicker.value);
  showNotice();
  run();
});
for (const action of ["toggle", "previous", "next", "mute"]) {
  element(action).addEventListener("click", () => run(action));
}
seek.addEventListener("input", () => {
  dragging = true;
  element("elapsed").textContent = formatTime(Number(seek.value));
});
seek.addEventListener("change", () => {
  dragging = false;
  run("seek", Number(seek.value));
});
seek.addEventListener("pointercancel", () => { dragging = false; });
seek.addEventListener("blur", () => { dragging = false; });

run();
setInterval(() => run(), 1000);
