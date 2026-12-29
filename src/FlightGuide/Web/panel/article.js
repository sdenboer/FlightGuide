// The Wikipedia article of a place, with a speaker behind each title that reads that section aloud. The PC does the reading.
const Article = (() => {
	const SHOW_PROBLEM_MS = 3000;
	const ENGLISH = 'https://en.';            // the guide's voice only speaks English
	let opened = null;                        // {link, page, content, picture, speakers}: a speaker is {button, section, id}

	function open(place) {
		const more = element('button', 'more'), content = element('div');
		const page = add(element('div', 'page'), content, more, element('small', '', 'From Wikipedia, CC BY-SA 4.0'));
		const article = {link: place.marker.wikipedia_link, page: page, content: content, picture: element('div', 'picture'), speakers: []};
		showSections(article, place.name, []);
		OverList.open('Wikipedia', page);
		opened = article;
		load(article, place.name, more, false);
	}
	/// First the short text, and with "Read more" all of it. The button also says how it goes.
	function load(article, name, more, isFull) {
		const offerMore = () => {
			more.textContent = 'Read more';
			more.onclick = () => load(article, name, more, true);
		};
		more.textContent = 'Loading…';
		more.onclick = null;
		getJson('/api/article?link=' + encodeURIComponent(article.link) + '&full=' + isFull).then(sections => {
			const scrolled = article.page.scrollTop;
			showSections(article, name, sections);
			article.page.scrollTop = scrolled;
			if (isFull) article.page.removeChild(more);
			else offerMore();
			if (!article.isPictureAsked) loadPicture(article);
		}, () => {
			more.textContent = "Wikipedia can't be reached";
			setTimeout(offerMore, SHOW_PROBLEM_MS);
		});
	}
	/// The text is there first. Without a picture nothing changes.
	function loadPicture(article) {
		article.isPictureAsked = true;
		getJson('/api/picture?link=' + encodeURIComponent(article.link)).then(picture => {
			if (!picture) return;
			const image = element('img');
			image.onload = () => showPicture(article, image, picture.credit);
			image.src = picture.image;
		}, () => {});
	}
	/// When you have scrolled already, the text you are reading stays where it is.
	function showPicture(article, image, credit) {
		const page = article.page, heightBefore = page.scrollHeight;
		add(article.picture, image, element('small', '', credit));
		if (page.scrollTop > 0) page.scrollTop += page.scrollHeight - heightBefore;
	}
	function showSections(article, name, sections) {
		article.content.innerHTML = '';
		article.speakers = [];
		add(article.content, titleLine(article, 'h1', name, sections.find(section => !section.title)), article.picture);
		sections.forEach(section => {
			if (section.title) add(article.content, titleLine(article, section.level > 2 ? 'h3' : 'h2', section.title, section));
			if (section.text) add(article.content, element('p', '', section.text));
		});
		drawSpeakers();
	}
	/// A title, with a speaker when there is text under it to read aloud.
	function titleLine(article, tag, title, section) {
		const line = add(element('div', 'title'), element(tag, '', title));
		if (!section || !section.text || article.link.indexOf(ENGLISH) !== 0) return line;
		const sameTitle = article.speakers.filter(speaker => speaker.section.title === section.title).length;
		const speaker = {button: element('button'), section: section, id: section.title + '#' + sameTitle};
		article.speakers.push(speaker);
		return add(line, speaker.button);
	}

	function drawSpeakers() {
		if (!opened || !OverList.isShown(opened.page) || Panel.isPressing) return;
		const reading = speakerThatReads(opened);
		opened.speakers.forEach(speaker => drawSpeaker(opened.link, speaker, speaker === reading));
	}
	function speakerThatReads(article) {
		const reading = Panel.status.voice_chat.voice.reading;
		if (!reading || reading.link !== article.link) return null;
		// "Read more" can give the section that is being read another title: then the first speaker is the stop button.
		return article.speakers.find(speaker => speaker.id === reading.section) || article.speakers[0];
	}
	function drawSpeaker(link, speaker, isReading) {
		const node = speaker.button, isBusy = Talk.isThinking() || Panel.status.ptt.live;
		node.style.display = Talk.isGuideHere() && !Panel.status.voice_chat.voice.problem ? '' : 'none';
		node.innerHTML = isReading ? STOP_ICON : SPEAKER_ICON;
		node.setAttribute('aria-label', isReading ? 'Stop' : 'Read aloud');
		if (isReading) {
			node.className = 'on';
			node.onclick = () => post('/api/stop-reading', {}).then(Panel.refresh);
			return;
		}
		node.className = isBusy ? 'busy' : '';
		node.onclick = isBusy ? null : () => readAloud(link, speaker);
	}
	function readAloud(link, speaker) {
		const section = speaker.section;
		post('/api/read-aloud', {link: link, section: speaker.id, title: section.title, text: section.text}).then(Panel.refresh);
	}

	return {open: open, drawSpeakers: drawSpeakers};
})();
