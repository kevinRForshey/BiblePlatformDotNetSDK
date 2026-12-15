// Small helper for the Audio Bibles demo page: reports playback position back to .NET (so the page
// can highlight the verse being read, using the chapter's verse timings) and supports seeking to a
// verse or playing just one verse (stopping at its end_ms).

const state = new WeakMap();

export function attach(audio, dotNetRef) {
    detach(audio);
    let lastSent = -1;
    const onTime = () => {
        const ms = Math.floor(audio.currentTime * 1000);
        const s = state.get(audio);
        if (s && s.stopAtMs !== null && ms >= s.stopAtMs) {
            s.stopAtMs = null;
            audio.pause();
        }
        // timeupdate fires ~4x/second; only cross the circuit when the position actually moved.
        if (Math.abs(ms - lastSent) >= 200) {
            lastSent = ms;
            dotNetRef.invokeMethodAsync("OnPlaybackPosition", ms);
        }
    };
    audio.addEventListener("timeupdate", onTime);
    state.set(audio, { onTime, stopAtMs: null });
}

export function detach(audio) {
    const s = audio && state.get(audio);
    if (s) {
        audio.removeEventListener("timeupdate", s.onTime);
        state.delete(audio);
    }
}

export function seek(audio, ms) {
    const s = state.get(audio);
    if (s) s.stopAtMs = null;
    audio.currentTime = ms / 1000;
    return audio.play();
}

export function playRange(audio, startMs, endMs) {
    const s = state.get(audio);
    if (s) s.stopAtMs = endMs;
    audio.currentTime = startMs / 1000;
    return audio.play();
}
