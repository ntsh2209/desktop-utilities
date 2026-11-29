// Chrome serializes this function and runs it inside the selected YouTube tab.
export async function controlPlayer(action, value) {
  const player = document.querySelector("#movie_player");
  const video = player?.querySelector("video.html5-main-video, video");
  if (location.pathname !== "/watch" || !video || !video.currentSrc) return null;

  function availableButton(selector) {
    const button = player.querySelector(selector);
    if (!button || button.disabled || button.getAttribute("aria-disabled") === "true" ||
        !button.getClientRects().length || getComputedStyle(button).visibility === "hidden") {
      return null;
    }
    return button;
  }

  const next = availableButton(".ytp-next-button");
  const previous = availableButton(".ytp-prev-button");
  const ad = player.classList.contains("ad-showing");
  let error = "";

  if (action === "toggle") {
    if (video.paused || video.ended) {
      try {
        await Promise.race([
          video.play(),
          new Promise((resolve) => setTimeout(resolve, 1000))
        ]);
      } catch {
        error = "Press Play once in the YouTube tab, then try again.";
      }
    } else {
      video.pause();
    }
  }
  if (action === "mute") video.muted = !video.muted;
  if (action === "next" && !ad) next?.click();
  if (action === "previous" && !ad) {
    if (previous) previous.click();
    else if (Number.isFinite(video.duration)) video.currentTime = 0;
  }
  if (action === "seek" && !ad && Number.isFinite(value) && Number.isFinite(video.duration)) {
    video.currentTime = Math.min(video.duration, Math.max(0, value));
  }

  const videoId = new URLSearchParams(location.search).get("v") || "";
  return {
    title: document.title.replace(/\s*-\s*YouTube$/, "").trim() || "YouTube video",
    videoId: /^[\w-]{11}$/.test(videoId) ? videoId : "",
    playing: !video.paused && !video.ended,
    muted: video.muted,
    position: Math.floor(video.currentTime),
    duration: Number.isFinite(video.duration) ? Math.floor(video.duration) : null,
    canNext: !ad && Boolean(next),
    canPrevious: !ad && Boolean(previous),
    canSeek: !ad && Number.isFinite(video.duration) && video.duration > 0,
    ad,
    error
  };
}
