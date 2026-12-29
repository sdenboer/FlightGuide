// Your tour and the fame (how well known a place must be), at the top of the list. The same choices as on the desktop page,
// where you make your own tours.
const Tours = (() => {
	const ICON_WIDTH = 28;
	let choice = null;                        // {tour, tours, fame, fame_steps}: the ids of what you picked, and all there is
	let shownFor = null;                      // what the status said about them when we read the choice

	function show(answer) {
		choice = answer;
		const tour = choice.tours.find(other => other.id === choice.tour), line = byId('tour');
		const step = choice.fame_steps.find(other => other.id === choice.fame);
		line.innerHTML = '';
		add(line, iconOf(tour), element('span', 'name', tour.label), element('span', 'fame', step.label));
		line.insertAdjacentHTML('beforeend', DOWN_ICON);
	}
	function read() { return getJson('/api/filters').then(show); }
	/// You can change them on the desktop page too: then the status says something else.
	function readWhenChanged(status) {
		const picked = status.flight.tour + '|' + status.fame;
		if (choice === null || picked !== shownFor) read().then(() => { shownFor = picked; });
	}
	function iconOf(tour) {
		const icon = element('div', 'icon');
		if (!tour.mine) icon.innerHTML = markerSvg(PRESET_ICON[tour.id], 'badge', ICON_WIDTH);
		return icon;
	}
	function rowFor(tour) {
		const row = add(element('div', 'row'), iconOf(tour), element('div', 'name', tour.label));
		if (tour.id === choice.tour) row.insertAdjacentHTML('beforeend', TICK_ICON);
		row.onclick = () => {
			OverList.close();
			post('/api/tour', {tour: tour.id}).then(show).then(Panel.refresh);
		};
		return row;
	}
	/// The steps next to each other. The page stays open, so you see what you picked.
	function fameButtons() {
		const buttons = element('div', 'buttons');
		const drawPicked = () => choice.fame_steps.forEach((step, i) => {
			buttons.children[i].className = step.id === choice.fame ? 'main' : '';
		});
		const pick = step => post('/api/fame', {fame: step.id}).then(show).then(drawPicked).then(Panel.refresh);
		choice.fame_steps.forEach(step => add(buttons, button('', step.label, () => pick(step))));
		drawPicked();
		return buttons;
	}
	function addGroup(page, title, tours) {
		if (!tours.length) return;
		add(page, element('h2', '', title));
		tours.forEach(tour => add(page, rowFor(tour)));
	}
	function open() {
		const page = add(element('div', 'page'), element('h2', '', 'Fame'), fameButtons());
		addGroup(page, 'My tours', choice.tours.filter(tour => tour.mine));
		addGroup(page, 'Presets', choice.tours.filter(tour => !tour.mine));
		OverList.open('Tour and fame', page);
	}

	byId('tour').onclick = () => read().then(open);

	return {readWhenChanged: readWhenChanged};
})();
