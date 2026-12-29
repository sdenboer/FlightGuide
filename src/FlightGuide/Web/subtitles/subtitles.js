// The sentence that the guide's voice is saying. FlightGuide decides what and how long (Subtitles.cs); this only shows it, as large as fits.
const Subtitles = (() => {
	const ASK_EVERY_MS = 250;
	const FONT_SIZES = [48, 42, 36, 32, 28, 24, 21, 18, 16];
	const box = document.getElementById('subtitle');

	function show(text) {
		if (box.textContent === text) return;
		box.textContent = text;
		fit();
	}
	/// The largest size at which the whole sentence is in the window.
	function fit() {
		FONT_SIZES.some(size => {
			box.style.fontSize = size + 'px';
			return box.offsetHeight <= window.innerHeight;
		});
	}
	/// With FlightGuide off there is nothing to show. It goes on asking, so the words are back when FlightGuide is.
	function ask() {
		return getJson('/api/subtitle').then(answer => answer.text, () => '').then(show).then(() => { setTimeout(ask, ASK_EVERY_MS); });
	}
	function start() {
		window.addEventListener('resize', fit);
		if (window.parent !== window) window.parent.postMessage({hello: true}, '*');
		return ask();
	}
	return {start: start};
})();
