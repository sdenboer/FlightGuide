// The flight plan of the GPS: its line, the numbers of our places in it, the group "In route", the buttons Add and Go now, and the Undo icon.
// gps.js does the reading and the changing.
const FlightPlan = (() => {
	const READ_EVERY_MS = 10000;
	const storage = window.localStorage || {};      // without it the places are remembered until the panel closes

	/// isSending: after you pressed a button; plan: as last read, or null; problem: why the button did nothing. Every press makes a new one.
	let gps = {isSending: false, plan: null, problem: ''};
	let askedAt = 0, isReading = false, isSilent = false;
	let inRoute = [];                         // our places in the plan, in its order: the first is number 1

	// ----- reading
	function readGps() { return Gps.read(Panel.status.flight); }
	function logProblem(error) { reportProblem(', GPS: ' + error.message); }
	/// Quietly, and one question at a time. After a problem the last plan stays, and only the first problem goes in the log.
	function read() {
		if (!Gps.isThere || gps.isSending || isReading) return;
		const before = gps;
		isReading = true;
		askedAt = performance.now();
		readGps().then(plan => {
			isSilent = false;
			if (gps !== before) return;       // you pressed a button since, and this can be the plan from before that
			gps.plan = plan;
			tellTheApp(plan);
		}, error => {
			if (!isSilent) logProblem(error);
			isSilent = true;
		}).then(() => { isReading = false; });
	}

	/// The desktop's map draws the line too, the list "Along GPS route" comes from it, and FlightGuide cannot ask the GPS itself.
	function tellTheApp(plan) {
		const beforeStops = plan.line.length - plan.stops.length;       // the airport you leave from is not a stop
		post('/api/flight-plan', {
			points: plan.line.map(point => ({lat: point.lat, lon: point.lon})), next: plan.next < 0 ? null : plan.next + beforeStops,
		}).catch(() => {});      // the next reading tells it again
	}

	// ----- changing
	/// change gets the plan as it is now, because you can change it in the GPS yourself, and gives the new one with or without this place.
	/// One change at a time: each sends the whole plan, so a second one could undo the first.
	function changePlan(place, change, whenDone) {
		if (gps.isSending) return;
		const before = gps.plan, sending = {isSending: true, plan: before, problem: '', place: place};
		let problem = "Your GPS doesn't answer";
		gps = sending;
		Panel.draw();
		readGps().then(plan => {
			problem = whyNotChange(plan, before);
			if (problem) throw Object.assign(new Error(problem), {plan: plan});
			problem = "Your GPS didn't take it";
			return change(plan);
		}).then(plan => {
			if (gps !== sending) return;      // the flight ended
			gps = {isSending: false, plan: plan, problem: ''};
			tellTheApp(plan);
			if (whenDone) whenDone();
		}, error => {
			logProblem(error);
			if (gps === sending) gps = {isSending: false, plan: error.plan || before, problem: error.pilotText || problem};
		}).then(Panel.draw);
	}
	function planName(route) {
		const from = route.departureAirport.ident, to = route.destinationAirport.ident;
		return from && to ? from + '–' + to : 'your plan';
	}
	/// Why nothing is sent, or ''. before: the plan that the panel showed when you pressed the button.
	function whyNotChange(plan, before) {
		// A GPS with a problem answers with an empty plan, or without the destination: sending that back would take yours out.
		if (before && before.line.length && !plan.line.length) return 'Your GPS has no plan now. Open this place again to start one.';
		if (before && before.route.destinationAirport.ident && !plan.route.destinationAirport.ident) {
			return 'Your GPS has no destination now. Open this place again to go on without it.';
		}
		// Without your next stop the place could end up behind you.
		if (plan.next >= 0) return '';
		if (!plan.hasDistance) return 'Unpause first, then try again';
		return plan.isNextTwice
			? 'Next waypoint is in your plan twice. Activate the right leg in your GPS.'
			: "Not possible during this leg of " + planName(plan.route) + '.';
	}

	// ----- the places you added are remembered: the guide book drops them when you are far away, and the GPS does not keep their names
	function placesAdded() {
		if (gps.plan === null) return [];
		return JSON.parse(storage.placesAdded || '[]').filter(place => Gps.positionOf(gps.plan, place) >= 0);
	}
	function remember(place) {
		storage.placesAdded = JSON.stringify(placesAdded().filter(other => other.name !== place.name).concat(place));
	}
	function isSamePlace(a, b) { return a.name === b.name && Gps.isSameSpot(a, b); }
	/// The added places that these places of the guide book do not have.
	function placesMissingFrom(places) {
		const isMissing = added => !places.some(place => isSamePlace(place, added));
		return placesAdded().filter(isMissing).map(added =>
			Object.assign(added, {key: 'added|' + added.name, list: 'added', where: wayText(added, Panel.status.map)}));
	}

	// ----- numbers
	/// Our places in the plan. A stop with a name is an airport or waypoint of your own.
	function findInRoute() {
		if (gps.plan === null) return [];
		const added = placesAdded();
		const placeAt = stop => {
			const here = Panel.places.filter(place => Gps.isSameSpot(place, stop));
			return here.find(place => added.some(other => other.name === place.name)) || here[0];
		};
		const found = gps.plan.stops.filter(stop => !stop.name).map(placeAt).filter(Boolean);
		return found.filter((place, i) => found.indexOf(place) === i);      // you can fly to a place twice
	}
	/// Its number in the flight plan, or 0.
	function numberOf(place) { return inRoute.findIndex(other => other.key === place.key) + 1; }

	// ----- the open place
	function isAdded(place) { return gps.plan !== null && Gps.positionOf(gps.plan, place) >= 0; }
	/// The part under the open place, or null: a place that is in your plan has its number and its Undo icon, and no more than that. "Next" is
	/// left out on purpose: you can fly past a waypoint that the GPS still waits for.
	function partFor(place) {
		if (gps.isSending && isSamePlace(gps.place, place)) return element('div', 'sending', 'Sending…');
		if (gps.problem) return element('div', 'sending', gps.problem);
		return isAdded(place) ? null : addButtons(place, gps.plan);
	}
	/// The icon that takes the place out of your plan again, or null when it is not in it.
	function undoButton(place) {
		if (!isAdded(place)) return null;
		return waitWhileSending(iconButton('', UNDO_ICON, 'Undo', () => changePlan(place, now => Gps.remove(now, place))));
	}
	function planButton(className, text, onPress) { return waitWhileSending(button(className, text, onPress)); }
	function waitWhileSending(node) {
		node.disabled = gps.isSending;
		return node;
	}
	/// "Add" when you have a plan, "Go now" when you have none, and both when the best moment for the place is later than now.
	function addButtons(place, plan) {
		const buttons = element('div', 'buttons'), here = Panel.status.map;
		const addAt = position => changePlan(place, now => Gps.add(now, position(now), place, Panel.status.map), () => remember(place));
		const addAtBest = () => addAt(now => Gps.bestPosition(now, place, Panel.status.map).position);
		const goNow = () => addAt(now => now.next);

		if (plan === null || plan.stops.length === 0) {
			return add(buttons, planButton('main', withMinutes('Go now', distanceNm(here, place)), goNow));
		}
		if (plan.next < 0) return add(buttons, planButton('main', 'Add', addAtBest));      // the best position depends on your next stop
		const best = Gps.bestPosition(plan, place, here);
		add(buttons, planButton('main', withMinutes('Add', best.nm), addAtBest));
		if (best.position !== plan.next) {
			add(buttons, planButton('', withMinutes('Go now', Gps.detourNm(plan, plan.next, place, here)), goNow));
		}
		return buttons;
	}
	function withMinutes(text, nm) {
		const minutes = minutesText(nm, Panel.status.map);
		return minutes ? text + ' ~' + minutes : text;
	}

	return {
		/// The sim is gone: the next flight has its own plan.
		forget: () => { gps = {isSending: false, plan: null, problem: ''}; },
		placeOpened: () => {
			gps.problem = '';
			read();
		},
		read: read,
		readWhenOld: () => { if (performance.now() - askedAt >= READ_EVERY_MS) read(); },
		/// Before every drawing: the map and the list show the same numbers.
		giveNumbers: () => { inRoute = findInRoute(); },
		/// The points of the plan in order, for the map.
		line: () => gps.plan === null ? [] : gps.plan.line,
		numberOf: numberOf, placesInRoute: () => inRoute, placesMissingFrom: placesMissingFrom, partFor: partFor, undoButton: undoButton,
	};
})();
