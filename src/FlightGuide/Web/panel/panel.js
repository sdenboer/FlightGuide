// The panel as a whole: asks FlightGuide once a second how things are, and lets every part draw it. README.md says which part does what.
const Panel = (() => {
	const REFRESH_MS = 1000;
	const WAITING = 'Waiting for sim', OFF = 'FlightGuide is off';

	const panel = {
		status: null,                         // the last answer to /api/status
		places: [],                           // every place on the map and in the list
		openedKey: null,                      // the key of the open place
		isPressing: false,                    // the mouse button is down
		opened: () => panel.places.find(place => place.key === panel.openedKey),
		draw: draw,
		refresh: () => getJson('/api/status').then(show, () => showMessage(OFF)),
	};

	/// A message instead of the map and the list, or '' to show those.
	function showMessage(text) {
		byId('message').textContent = text;
		byId('main').className = text ? 'message' : '';
		if (!text) PlacesMap.measure();
	}
	function draw() {
		if (panel.isPressing) return;         // a press only counts when the button is still the same one when you let go
		FlightPlan.giveNumbers();
		PlacesMap.drawPlan();
		PlacesMap.drawMarkers();
		PlaceList.draw();
	}
	function show(status) {
		const wasFlying = byId('main').className === '';
		panel.status = status;
		if (status.flight.status !== 'ok' || status.map.lat === undefined) {
			FlightPlan.forget();
			showMessage(WAITING);
			return;
		}
		if (!wasFlying) {
			showMessage('');
			FlightPlan.read();
		}
		FlightPlan.readWhenOld();
		Tours.readWhenChanged(status);
		const listed = placesOf(status);
		panel.places = listed.concat(FlightPlan.placesMissingFrom(listed));
		keepOpen();
		PlacesMap.drawPlane();
		PlacesMap.drawRanges();
		draw();
		Talk.draw();
		Telling.draw();
		Article.drawSpeakers();
	}
	/// While you fly, a place goes to another list, from ahead to around you to passed. It stays open.
	function keepOpen() {
		if (!panel.openedKey || panel.opened()) return;
		const name = panel.openedKey.slice(panel.openedKey.indexOf('|') + 1), place = panel.places.find(other => other.name === name);
		panel.openedKey = place ? place.key : null;
	}
	function keepRefreshing() {
		const again = () => setTimeout(keepRefreshing, REFRESH_MS);
		panel.refresh().then(again, error => {
			again();
			throw error;                      // goes in the log, see below
		});
	}

	document.addEventListener('mousedown', () => { panel.isPressing = true; }, true);
	document.addEventListener('click', () => { panel.isPressing = false; }, true);
	document.addEventListener('mouseup', () => setTimeout(() => { panel.isPressing = false; }), true);      // after the click
	document.addEventListener('mouseleave', () => { panel.isPressing = false; });
	window.addEventListener('error', event => reportProblem(': ' + event.message + ' (' + event.filename + ':' + event.lineno + ')'));
	window.addEventListener('unhandledrejection', event => {
		reportProblem(': ' + (event.reason && event.reason.stack || event.reason));
		Talk.showFailure();
	});
	window.addEventListener('resize', () => {
		PlacesMap.freePartChanged();
		PlaceList.scrollToOpened();
	});

	panel.start = () => {
		showMessage(WAITING);
		if (Gps.isThere) Gps.sayHello();
		keepRefreshing();
	};
	return panel;
})();
Panel.start();
