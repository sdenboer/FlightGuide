// The list of the guide book: a row for every place, and the open place with what you can do with it.
const PlaceList = (() => {
	const ICON_WIDTH = 28;
	let isGuideBookShown = true;
	let isTouched = false;                    // a touch screen has no mouse to light things up for

	/// What the list shows, from top to bottom. A place that is in the plan of the GPS is only in the first group.
	function groups() {
		const guideBook = Panel.status.groups.map(group => {
			const list = group.places[0].marker.list;
			return {list: list, title: group.title, places: Panel.places.filter(place => place.list === list && !FlightPlan.numberOf(place))};
		});
		return [{list: 'in_route', title: 'In route', places: FlightPlan.placesInRoute()}].concat(guideBook);
	}
	function draw() {
		const list = byId('list'), scrolled = list.scrollTop;
		const before = rowOf(Panel.openedKey), topBefore = before && topOf(before);
		list.innerHTML = '';
		groups().filter(group => group.places.length > 0).forEach(group => add(list, cardFor(group)));
		if (!Panel.places.length) add(list, element('div', 'empty', 'No places'));
		// Rows above the open one come and go: scroll along, so it stays where it was on the screen.
		list.scrollTop = scrolled;
		const after = rowOf(Panel.openedKey);
		if (before && after) list.scrollTop += topOf(after) - topBefore;
	}
	function rowOf(key) { return Array.from(byId('list').querySelectorAll('.row')).find(row => row.placeKey === key); }
	function topOf(row) { return row.getBoundingClientRect().top; }
	function cardFor(group) {
		const card = add(element('div', 'group'), element('h2', group.list === 'ahead_now' ? 'now' : '', group.title));
		group.places.forEach(place => add(card, rowFor(place)));
		return card;
	}
	function rowFor(place) {
		const icon = element('div', place.fitsTour ? 'icon fit' : 'icon');
		icon.innerHTML = PlacesMap.iconOf(place, 'badge', ICON_WIDTH);
		const row = add(element('div', 'row'), icon, element('div', 'name', place.name), element('div', 'where', place.where));
		row.placeKey = place.key;
		row.onclick = () => press(place.key);
		row.onmouseenter = () => light(place.key, true);
		row.onmouseleave = () => light(place.key, false);
		if (place.key !== Panel.openedKey) return row;
		const open = add(element('div', 'open'), row, aboutLine(place));
		const planPart = Gps.isThere ? FlightPlan.partFor(place) : null;
		return planPart ? add(open, planPart) : open;
	}

	/// What the place is, and the buttons to hear about it, read its article, keep it and take it out of the flight plan.
	function aboutLine(place) {
		const line = add(element('div', 'about'), element('span', '', place.about)), marker = place.marker;
		if (marker.wikipedia && Talk.isGuideHere()) {
			const isThinking = Talk.isThinking();
			const tell = () => post('/api/tell-about', marker).then(Panel.refresh);
			add(line, iconButton(isThinking ? 'busy' : '', TELL_ICON, 'Tell me about this', isThinking ? null : tell));
		}
		if (marker.wikipedia_link) add(line, iconButton('', WIKIPEDIA_ICON, 'Wikipedia', () => Article.open(place)));
		if (marker.id) {
			add(line, iconButton(place.list === 'your_picks' ? 'on' : '', STAR_ICON, 'Your picks', () => togglePick(place)));
		}
		const undo = FlightPlan.undoButton(place);
		if (undo) add(line, undo);
		return line;
	}
	function togglePick(place) {
		const marker = place.marker;
		post('/api/pick', {
			id: marker.id, name: place.name, type: marker.type, filter: marker.filter, lat: place.lat, lon: place.lon,
			wikipedia: marker.wikipedia, wikipedia_link: marker.wikipedia_link, about: marker.description,
			pick: place.list !== 'your_picks',
		}).then(Panel.refresh);
	}

	/// Opens the place, or closes it when it is open.
	function press(key) {
		Panel.openedKey = Panel.openedKey === key ? null : key;
		const place = Panel.opened();
		if (place) {
			PlacesMap.bringIntoView(place);
			FlightPlan.placeOpened();
		}
		Panel.draw();
		scrollToOpened();
	}
	/// With the guide book hidden, a place on the map brings it back with that place open.
	function pressMarker(key) {
		OverList.close();
		if (!isGuideBookShown) {
			Panel.openedKey = null;
			showGuideBook(true);
		}
		press(key);
	}
	function showGuideBook(show) {
		isGuideBookShown = show;
		document.body.className = show ? '' : 'guideBookHidden';
		byId('guideBook').className = show ? 'on' : '';
		PlacesMap.freePartChanged();
		scrollToOpened();
	}
	/// Scrolls the list just enough to show the open place.
	function scrollToOpened() {
		const list = byId('list'), open = list.querySelector('.open');
		if (!open) return;
		const area = list.getBoundingClientRect(), box = open.getBoundingClientRect();
		if (box.bottom > area.bottom) list.scrollTop += box.bottom - area.bottom;
		else if (box.top < area.top) list.scrollTop -= area.top - box.top;
	}
	/// The row and the marker of a place light up together.
	function light(key, on) {
		if (isTouched) return;
		PlacesMap.light(key, on);
		const row = rowOf(key);
		if (row) row.classList.toggle('lit', on);
	}

	byId('guideBook').onclick = () => showGuideBook(!isGuideBookShown);
	document.addEventListener('touchstart', () => { isTouched = true; });

	return {
		draw: draw, pressMarker: pressMarker, showGuideBook: showGuideBook, light: light, scrollToOpened: scrollToOpened,
		isGuideBookShown: () => isGuideBookShown,
	};
})();

/// A page over the list, with a way back: a Wikipedia article or the tours.
const OverList = {
	open: (title, page) => {
		const over = byId('article');
		over.innerHTML = '';
		add(over, add(element('div', 'bar'), button('', '← Back', OverList.close), element('span', '', title)), page);
		over.className = 'shown';
	},
	close: () => { byId('article').className = ''; },
	isShown: page => byId('article').className === 'shown' && page.parentNode === byId('article'),
};
