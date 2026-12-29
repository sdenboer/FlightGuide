// The flight plan in the plane's GPS. Only the toolbar window can reach the sim (ToolbarPanel\...\FlightGuidePanel.js), so this asks it by message.
// The plan goes to the GPS as a whole: read it, put one point in, send it, and read it again to see that the GPS took it.
const Gps = (() => {
	const SAME_SPOT_DEGREES = .0005;          // about 55 metres: a GPS can round the spot, and in a town places are close together
	// How far the GPS's next point can be off: a fixed part, a part of the distance (a GPS counts with a slightly larger earth: 0.11%), and what
	// the plane flies in a second.
	const NEXT_STOP_WITHIN_NM = .05, NEXT_STOP_WITHIN_PART = .002, SECONDS_PER_HOUR = 3600;
	const HOME_WITHIN_NM = 3;                 // on the ground and this close to the airport you leave from, your flight has not begun
	const LONGEST_WAIT_MS = 8000, READS_AFTER_SENDING = 4, BETWEEN_READS_MS = 1500;
	const waiting = new Map();                // question number -> what to do with the answer
	const spots = new Map();                  // where airports and waypoints are, by their code
	let lastQuestion = Date.now();            // not 0: an answer can still come for the page from before you closed and opened the panel

	window.addEventListener('message', event => {
		const settle = event.source === window.parent && waiting.get(event.data.id);
		if (!settle) return;
		waiting.delete(event.data.id);
		settle(event.data);
	});
	function wait(milliseconds) { return new Promise(resolve => setTimeout(resolve, milliseconds)); }
	function ask(question, details) {
		const id = ++lastQuestion;
		return new Promise((resolve, reject) => {
			waiting.set(id, reply => reply.problem ? reject(new Error(reply.problem)) : resolve(reply.answer));
			window.parent.postMessage({id: id, question: question, details: details}, '*');
			setTimeout(() => { if (waiting.delete(id)) reject(new Error('No answer to ' + question)); }, LONGEST_WAIT_MS);
		});
	}

	function isSameSpot(a, b) { return Math.abs(a.lat - b.lat) < SAME_SPOT_DEGREES && Math.abs(a.lon - b.lon) < SAME_SPOT_DEGREES; }
	/// An airport or waypoint of your own is never our place, also when it is on the same spot.
	function isOurs(stop, place) { return !stop.name && isSameSpot(stop, place); }
	/// A problem with words for the pilot, and the plan as the GPS has it now when that is known.
	function problemFor(message, pilotText, plan) { return Object.assign(new Error(message), {pilotText: pilotText, plan: plan}); }
	function noIcao() { return {__Type: 'JS_ICAO', type: '', region: '', airport: '', ident: ''}; }
	function leg(details) {
		return Object.assign({__Type: 'JS_EnrouteLeg', fixIcao: noIcao(), via: '', isPpos: false, hasLatLon: false, lat: 0, lon: 0, hasPointBearingDistance: false,
			referenceIcao: noIcao(), bearing: 0, distance: 0, altitude: null, name: ''}, details);
	}
	function legTo(spot, name) { return leg({hasLatLon: true, lat: spot.lat, lon: spot.lon, name: name}); }

	/// Where an airport or waypoint is. A place does not move, so it is asked once.
	function spotOf(icao) {
		const code = [icao.type, icao.region, icao.airport, icao.ident].join('|');
		if (spots.has(code)) return Promise.resolve(spots.get(code));
		return ask('spot', icao).then(spot => { spots.set(code, spot); return spot; }, () => {
			throw problemFor('No spot for ' + icao.ident, "The sim can't find " + icao.ident + ' of your plan');
		});
	}
	/// The points still to choose from: the enroute points and the destination.
	function stopsOf(route) {
		const stops = route.enroute.map(point => point.hasLatLon
			? Promise.resolve({lat: point.lat, lon: point.lon, name: '', via: ''})
			: spotOf(point.fixIcao).then(spot => ({lat: spot.lat, lon: spot.lon, name: point.fixIcao.ident, via: point.via})));
		const destination = route.destinationAirport;
		if (destination.ident) stops.push(spotOf(destination).then(spot => ({lat: spot.lat, lon: spot.lon, name: destination.ident, via: ''})));
		return Promise.all(stops);
	}
	/// The GPS gives 0 when it has not worked out the distance, for example after a change of the plan while the sim is paused.
	function hasDistance(next) { return next.nm > 0; }
	/// The stops where the GPS's distance and bearing point, because the position it gives can be an old one. More than one when a stop is in the
	/// plan twice, none when the GPS is somewhere in a departure, an airway or an approach.
	function stopsAtNext(stops, next, flight) {
		if (!hasDistance(next)) return [];
		const spot = spotFrom(next.plane, next.bearing, next.nm), within = NEXT_STOP_WITHIN_NM + next.nm * NEXT_STOP_WITHIN_PART + flight.speed_kt / SECONDS_PER_HOUR;
		return stops.filter(stop => distanceNm(stop, spot) <= within);
	}
	/// Before a round trip the GPS can point at the airport you leave from, which is also your last stop.
	function isAtHome(line, stops, next, flight) {
		const hasDeparture = line.length > stops.length;
		return flight.on_ground && hasDeparture && distanceNm(line[0], next.plane) <= HOME_WITHIN_NM && next.nm <= HOME_WITHIN_NM;
	}
	/// The stop you are flying to, as its position in the plan; -1 when that is unclear.
	function positionOfNext(line, stops, next, atNext, flight) {
		if (!stops.length || isAtHome(line, stops, next, flight)) return 0;
		if (!atNext.length && flight.on_ground) return 0;
		return atNext.length === 1 ? stops.indexOf(atNext[0]) : -1;
	}
	/// The plan from its first to its last point: the airport you leave from, and the stops.
	function lineOf(route, stops) {
		const departure = route.departureAirport;
		return departure.ident ? spotOf(departure).then(spot => [spot].concat(stops)) : Promise.resolve(stops);
	}
	/// The next point is asked last: you can pass a waypoint while the plan is on its way.
	function read(flight) {
		return ask('route').then(route => stopsOf(route).then(stops => lineOf(route, stops).then(line => ask('next').then(next => {
			const atNext = stopsAtNext(stops, next, flight);
			return {
				route: route, stops: stops, line: line, next: positionOfNext(line, stops, next, atNext, flight), isNextTwice: atNext.length > 1,
				hasDistance: hasDistance(next), flight: flight,
			};
		}))));
	}

	/// How much longer the way gets with the place before the stop at this position.
	function detourNm(plan, position, place, plane) {
		const before = position === plan.next ? plane : plan.stops[position - 1], after = plan.stops[position];
		return distanceNm(before, place) + (after ? distanceNm(place, after) - distanceNm(before, after) : 0);
	}
	/// A GPS can have the airport at the end as an ordinary waypoint, without a destination.
	function endsAtAirport(route) {
		const last = route.enroute[route.enroute.length - 1];
		return !!route.destinationAirport.ident || (last !== undefined && last.fixIcao.type === 'A');
	}
	/// Where the place makes the way the least longer: {position, nm}. Never past the airport at the end, nor halfway an airway.
	function bestPosition(plan, place, plane) {
		const last = endsAtAirport(plan.route) ? plan.stops.length - 1 : plan.stops.length;
		let best = {position: plan.next, nm: detourNm(plan, plan.next, place, plane)};
		for (let position = plan.next + 1; position <= last; position++) {
			const nm = detourNm(plan, position, place, plane);
			if (!(plan.stops[position] && plan.stops[position].via) && nm < best.nm) best = {position: position, nm: nm};
		}
		return best;
	}
	function positionOf(plan, place) { return plan.stops.findIndex(stop => isOurs(stop, place)); }

	/// The GTN 750 gives an airway with its last point, "V12.ABQ", and leaves out the airway when it gets that back.
	function withAirwayName(point) { return Object.assign({}, point, {via: point.via.split('.')[0]}); }
	/// Sends the plan with these points. A "present position" point makes the GPS fly straight to the point after it; without one it would
	/// choose a leg by itself.
	function send(plan, points, fliesStraightToNext) {
		const enroute = points.map(withAirwayName);
		if (fliesStraightToNext) {
			if (enroute[plan.next]) enroute[plan.next].via = '';
			enroute.splice(plan.next, 0, leg({isPpos: true}));
		}
		return ask('send', Object.assign({}, plan.route, {enroute: enroute}));
	}
	function isSameStop(a, b) { return a.name === b.name && isSameSpot(a, b); }
	/// These stops are all in the plan, in this order. A GPS can have more, such as the points of an airway.
	function hasStops(plan, stops) {
		let found = 0;
		plan.stops.forEach(stop => { if (found < stops.length && isSameStop(stop, stops[found])) found++; });
		return found === stops.length;
	}
	function proceduresOf(route) { return JSON.stringify([route.departureAirport.ident, route.departure, route.arrival, route.approach]); }
	/// Reads until the GPS shows the change and the rest of the plan: a GPS that loses a part of it does not say so. One answer that does not
	/// come is no problem: a GPS can be slow while it loads a plan.
	function readUntil(isChanged, before, stopsToKeep) {
		// A GPS makes one of the same stop twice in a row.
		const toKeep = stopsToKeep.filter((stop, i) => i === 0 || !isSameStop(stop, stopsToKeep[i - 1]));
		const isComplete = plan => hasStops(plan, toKeep) && proceduresOf(plan.route) === proceduresOf(before.route);
		const readAgain = (readsLeft, lastPlan) => wait(BETWEEN_READS_MS).then(() => read(before.flight)).catch(() => lastPlan).then(plan => {
			if (plan && isChanged(plan) && isComplete(plan)) return plan;
			if (readsLeft <= 1) throw whatWentWrong(isChanged, plan);
			return readAgain(readsLeft - 1, plan);
		});
		return readAgain(READS_AFTER_SENDING, null);
	}
	function whatWentWrong(isChanged, plan) {
		if (!plan) return problemFor('The GPS did not answer after sending', "Your GPS doesn't answer. Check your plan there.");
		if (!isChanged(plan)) return problemFor('The GPS did not take the plan', "Your GPS didn't take it", plan);
		return problemFor('The GPS lost a part of the plan', 'Your GPS lost a part of your plan. Check it there.', plan);
	}
	/// Puts the place in the plan before the stop at this position, and gives the plan as the GPS has it then. A place that is already in it is
	/// not sent again: twice the same stop makes the next one unclear.
	function add(plan, position, place, plane) {
		if (positionOf(plan, place) >= 0) return plan;
		const enroute = plan.route.enroute.slice(), isEmpty = !plan.stops.length && !plan.route.departureAirport.ident;
		enroute.splice(position, 0, legTo(place, place.name));
		const changed = Object.assign({}, plan);
		if (isEmpty) {                        // a GPS only flies to a point when there is another one before it
			enroute.unshift(legTo(plane, 'Start'));
			changed.next = 1;
		}
		// Before take-off a departure procedure comes first: straight to the place would skip it.
		const fliesStraight = !plan.flight.on_ground || (position === plan.next && !plan.route.departure);
		const stopsToKeep = plan.stops.slice(plan.next);
		return send(changed, enroute, fliesStraight).then(() => readUntil(now => positionOf(now, place) >= 0, plan, stopsToKeep));
	}
	/// A spot that is left alone, without an airport, is our "Start": the GPS does not keep that name. There is nothing to fly then.
	function isOnlyStart(enroute, route) {
		return enroute.length === 1 && enroute[0].hasLatLon && !route.departureAirport.ident && !route.destinationAirport.ident;
	}
	/// You can have taken the place out in the GPS yourself: then there is nothing to send.
	function remove(plan, place) {
		if (positionOf(plan, place) < 0) return plan;
		const others = plan.route.enroute.filter((point, i) => !isOurs(plan.stops[i], place)), enroute = isOnlyStart(others, plan.route) ? [] : others;
		const takenOutBeforeNext = plan.stops.slice(0, plan.next).filter(stop => isOurs(stop, place)).length;
		const changed = Object.assign({}, plan, {next: plan.next - takenOutBeforeNext});
		const hasNext = changed.next < enroute.length || !!plan.route.destinationAirport.ident;
		const stopsToKeep = enroute.length ? plan.stops.slice(plan.next).filter(stop => !isOurs(stop, place)) : [];
		return send(changed, enroute, hasNext && !plan.flight.on_ground).then(() => readUntil(now => positionOf(now, place) < 0, plan, stopsToKeep));
	}

	return {
		/// In a normal browser there is no sim to ask.
		isThere: window.parent !== window,
		/// Tells the toolbar window that the page is here.
		sayHello: () => window.parent.postMessage({hello: true}, '*'),
		read: read, isSameSpot: isSameSpot, bestPosition: bestPosition, detourNm: detourNm, positionOf: positionOf, add: add, remove: remove,
	};
})();
