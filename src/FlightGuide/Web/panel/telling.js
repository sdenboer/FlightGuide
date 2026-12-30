// The card next to the microphone, and the ring on the map: what the guide is telling about by itself. FlightGuide says from when until when
// (SpeakingUp.Telling); this only draws it.
const Telling = (() => {
	const ICON_WIDTH = 48;
	const CHEVRON = '<svg class="i chevron" viewBox="0 0 24 24"><path d="M9 6l6 6-6 6"/></svg>';
	let card = null;                          // {key, where}

	function draw() {
		if (Panel.isPressing) return;
		const telling = Panel.status.voice_chat.voice.telling, box = byId('telling');
		PlacesMap.drawTold(telling && telling.kind !== 'Region' ? telling : null);
		const key = telling ? telling.kind + '|' + telling.place.name : '';
		if (!card || card.key !== key) {
			box.innerHTML = '';
			card = telling ? newCard(key, telling, box) : null;
			box.className = !telling ? '' : telling.place.wikipedia_link ? 'shown' : 'shown flat';
			box.onclick = telling && telling.place.wikipedia_link ? () => openArticle(telling.place) : null;
		}
		if (card) card.where.textContent = whereText(telling);
	}
	function newCard(key, telling, box) {
		const picture = element('div', 'thumb'), where = element('div', 'at');
		picture.innerHTML = markerSvg(telling.place.filter, 'badge', ICON_WIDTH);
		add(box, picture, add(element('div', 'words'), element('div', 'called', telling.place.name), where));
		if (telling.place.wikipedia_link) {
			box.insertAdjacentHTML('beforeend', CHEVRON);
			loadPicture(telling.place.wikipedia_link, picture);
		}
		return {key: key, where: where};
	}
	/// Until it is there, and without one, the card shows the icon. A late one goes into the card it was asked for, which is gone by then.
	function loadPicture(link, box) {
		getJson('/api/picture?link=' + encodeURIComponent(link)).then(picture => {
			if (!picture) return;
			const image = element('img');
			image.onload = () => {
				box.innerHTML = '';
				add(box, image);
			};
			image.src = picture.image;
		}, () => {});
	}
	function openArticle(place) {
		PlaceList.showGuideBook(true);
		Article.open({name: place.name, marker: place});
	}

	/// "Ahead on the left · 2.4 nm", "Story · 25 nm west" or "About this area".
	function whereText(telling) {
		const now = telling.now;
		if (telling.kind === 'Region') return 'About this area';
		if (telling.kind === 'Past') return 'Story · ' + milesText(now.dist_nm) + ' ' + now.compass;
		const side = now.side.charAt(0).toUpperCase() + now.side.slice(1);
		return now.side === 'right below' ? side : side + ' · ' + milesText(now.dist_nm);
	}

	return {draw: draw, whereText: whereText};
})();
