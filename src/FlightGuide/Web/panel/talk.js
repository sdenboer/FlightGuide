// Talking to the guide: FlightGuide on the PC listens and talks, the button here only holds its push-to-talk key.
const Talk = (() => {
	const SHOW_FAILURE_MS = 5000;
	const AFTER_PRESS_MS = 100;               // FlightGuide needs a moment to start or stop listening

	let failedAt = null;                      // when something in the panel went wrong

	function isThinking() { return Panel.status.voice_chat.status.phase === 'Thinking'; }
	function draw() {
		byId('mic').className = lookOfMic();
		byId('mic').style.display = Panel.status.uses_ai ? '' : 'none';      // without AI nobody listens
		byId('talkText').textContent = text();
	}
	function lookOfMic() {
		if (!Panel.status.ptt_enabled) return 'off';
		if (Panel.status.ptt.live) return 'listening';
		return Panel.status.voice_chat.voice.is_talking ? 'talking' : '';
	}
	function text() {
		const guide = Panel.status.voice_chat;
		if (Panel.status.ptt.live) return 'Listening…';
		if (isThinking()) return 'Thinking…';
		if (failedAt !== null && Date.now() - failedAt < SHOW_FAILURE_MS) return 'Something went wrong';
		if (guide.problem) return guide.problem;
		if (guide.voice.telling) return '';      // the card is there instead
		if (guide.voice.is_talking) return 'Talking…';
		return guide.voice.is_quiet ? 'Paused' : Panel.status.ptt.problem || '';
	}

	byId('mic').onclick = () => {
		if (!Panel.status || !Panel.status.ptt_enabled) return;
		post('/api/talk', {hold: !Panel.status.ptt.live}).then(() => setTimeout(Panel.refresh, AFTER_PRESS_MS));
	};
	/// The panel is closed while you talk: let go of the key.
	window.addEventListener('pagehide', () => {
		if (Panel.status && Panel.status.ptt.live) navigator.sendBeacon('/api/talk', '{"hold":false}');
	});

	return {
		draw: draw, isThinking: isThinking,
		showFailure: () => { failedAt = Date.now(); },
		/// Only when FlightGuide itself is the guide: Claude Desktop cannot be made to talk.
		isGuideHere: () => Panel.status.voice_chat.status.phase === 'Ready' || isThinking(),
	};
})();
