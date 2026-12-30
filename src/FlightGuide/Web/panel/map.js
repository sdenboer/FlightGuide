// The map: the plane, its ranges, the line of the flight plan, and a marker for every place.
const PlacesMap = (() => {
	const PLANE_ICON = '<svg width="40" height="40" viewBox="0 0 24 24">'
		+ '<path d="M12 2l7 18-7-4-7 4z" fill="#c2410c" stroke="#fff" stroke-width="1.5"/></svg>';
	const FIRST_ZOOM = 11, FURTHEST_ZOOM = 3, CLOSEST_ZOOM = 17, DOTS_BELOW_ZOOM = 10;
	const METRES_PER_NM = 1852;
	const PLANE_ABOVE_ALL = 5000, PIN_ABOVE_OTHERS = 1000, NUMBER_ABOVE_OTHERS = 500;
	const GUIDE_BOOK_BESIDE_THE_MAP = .8;          // narrower than this part of the map it is on its right, else at the bottom
	const MARGIN = {left: 90, top: 125, right: 70, bottom: 30};      // around an open place: the buttons, and half a marker
	const RING = 46, RING_ABOVE_PIN = 29;     // a pin has its icon above its spot
	const AWAY = {width: 92, height: 34, margin: 10, buttons: 60};       // the label for a place outside the map; the buttons are along two sides
	/// width, height, and how far down its spot is
	const SIZES = {
		pin: {width: 38, height: 48, spot: 48},
		badge: {width: 30, height: 30, spot: 15},
		dot: {width: 18, height: 18, spot: 9},
	};

	const map = L.map('map', {
		zoomControl: false, attributionControl: false, minZoom: FURTHEST_ZOOM, maxZoom: CLOSEST_ZOOM,
		keyboard: false, zoomAnimation: false, fadeAnimation: false,
	});
	L.tileLayer('/tiles/{z}/{x}/{y}.png', {minZoom: FURTHEST_ZOOM, maxZoom: CLOSEST_ZOOM}).addTo(map);
	const plane = L.marker([0, 0], {
		interactive: false, zIndexOffset: PLANE_ABOVE_ALL,
		icon: L.divIcon({className: 'marker', iconSize: [40, 40], iconAnchor: [20, 20], html: PLANE_ICON}),
	});
	const planEdge = L.polyline([], {color: '#fff', weight: 9, interactive: false}).addTo(map);      // it keeps the line apart from the roads
	const planLine = L.polyline([], {color: '#7b2fd0', weight: 5, interactive: false}).addTo(map);
	const ranges = L.layerGroup().addTo(map);
	const markers = new Map();                // a place's key -> {marker, look, number}
	const ring = L.marker([0, 0], {interactive: false, keyboard: false, zIndexOffset: PIN_ABOVE_OTHERS});
	let told = null;                          // what the guide is telling about: {spot, nm}
	let isPlaced = false, isFollowing = true, areRangesShown = false;

	/// In a narrow window the guide book is at the bottom of the map instead.
	function isGuideBookBeside() {
		return byId('side').getBoundingClientRect().width < byId('map').getBoundingClientRect().width * GUIDE_BOOK_BESIDE_THE_MAP;
	}
	/// The part of the map that the guide book lies over: none while it is hidden.
	function covered() {
		if (!PlaceList.isGuideBookShown()) return {right: 0, bottom: 0};
		const area = byId('map').getBoundingClientRect(), guideBook = byId('side').getBoundingClientRect();
		return isGuideBookBeside() ? {right: area.right - guideBook.left, bottom: 0} : {right: 0, bottom: area.bottom - guideBook.top};
	}
	/// The plane goes in the middle of the part that the guide book leaves free.
	function centre(zoom) {
		const here = Panel.status.map, hidden = covered();
		const middle = map.project([here.lat, here.lon], zoom).add([hidden.right / 2, hidden.bottom / 2]);
		map.setView(map.unproject(middle, zoom), zoom, {animate: false});
	}
	function follow(on) {
		isFollowing = on;
		byId('follow').className = on ? 'on' : '';
		if (on && isPlaced) centre(map.getZoom());
	}
	function drawPlane() {
		const here = Panel.status.map;
		plane.setLatLng([here.lat, here.lon]);
		if (!isPlaced) centre(FIRST_ZOOM);
		else if (isFollowing) centre(map.getZoom());
		isPlaced = true;
		plane.addTo(map);
		plane.getElement().firstChild.style.transform = 'rotate(' + (here.heading || 0) + 'deg)';
	}

	/// The circle around you, and the strips ahead of you and along your course.
	function drawRanges() {
		ranges.clearLayers();
		const here = Panel.status && Panel.status.map;
		if (!areRangesShown || !here || !here.ranges) return;
		const sizes = here.ranges;
		L.circle([here.lat, here.lon], {
			radius: sizes.around_nm * METRES_PER_NM, color: '#c2410c', weight: 2, fillOpacity: .04, interactive: false,
		}).addTo(ranges);
		if (here.track !== undefined) {
			L.polygon(strip(here, here.track, sizes.track_ahead_nm, sizes.track_width_nm), {
				color: '#2c84db', weight: 2, fillOpacity: .12, interactive: false,
			}).addTo(ranges);
		}
		if (here.course !== undefined) {
			L.polygon(strip(here, here.course, sizes.course_ahead_nm, sizes.course_width_nm), {
				color: '#7a5410', weight: 2, dashArray: '5 5', fillOpacity: .05, interactive: false,
			}).addTo(ranges);
		}
	}
	/// The corners of a strip that starts here.
	function strip(here, direction, lengthNm, halfWidthNm) {
		const left = spotFrom(here, direction - 90, halfWidthNm), right = spotFrom(here, direction + 90, halfWidthNm);
		const corners = [left, spotFrom(left, direction, lengthNm), spotFrom(right, direction, lengthNm), right];
		return corners.map(spot => [spot.lat, spot.lon]);
	}

	function drawPlan() {
		const points = FlightPlan.line().map(point => [point.lat, point.lon]);
		planEdge.setLatLngs(points);
		planLine.setLatLngs(points);
	}

	/// As on the desktop: a dot without an article or zoomed out far, faded when it is a recommendation, a yellow glow when it is your pick.
	function lookOf(place) {
		if (place.key === Panel.openedKey) return 'pin';
		if (place.list === 'your_picks') return 'badge picked';
		if (FlightPlan.numberOf(place)) return 'badge';
		const shape = place.marker.wikipedia && map.getZoom() >= DOTS_BELOW_ZOOM ? 'badge' : 'dot';
		return place.list === 'recommendations' ? shape + ' far' : shape;
	}
	/// The icon of a place, with its number in the flight plan when it has one. The list has it too.
	function iconOf(place, shape, width) {
		const number = FlightPlan.numberOf(place);
		const chip = number ? '<b class="number">' + number + '</b>' : '';
		return markerSvg(place.marker.filter, shape, width) + chip;
	}
	function drawMarkers() {
		const keys = new Set(Panel.places.map(place => place.key));
		markers.forEach((drawn, key) => {
			if (keys.has(key)) return;
			drawn.marker.remove();
			markers.delete(key);
		});
		Panel.places.forEach(drawMarker);
	}
	function drawMarker(place) {
		if (!markers.has(place.key)) markers.set(place.key, newMarker(place));
		const drawn = markers.get(place.key), look = lookOf(place), number = FlightPlan.numberOf(place);
		drawn.marker.setLatLng([place.lat, place.lon]);
		if (drawn.look === look && drawn.number === number) return;
		drawn.look = look;
		drawn.number = number;
		const shape = look.split(' ')[0], size = SIZES[shape];
		drawn.marker.setIcon(L.divIcon({
			className: 'marker ' + look, iconSize: [size.width, size.height], iconAnchor: [size.width / 2, size.spot],
			html: iconOf(place, shape, size.width),
		}));
		drawn.marker.setZIndexOffset(heightOf(shape, number));
		drawn.marker.addTo(map);              // not before it has an icon: Leaflet would ask for its own
	}
	function heightOf(shape, number) {
		if (shape === 'pin') return PIN_ABOVE_OTHERS;
		return number ? NUMBER_ABOVE_OTHERS : 0;
	}
	function newMarker(place) {
		const marker = L.marker([place.lat, place.lon], {keyboard: false});
		marker.on('click', () => PlaceList.pressMarker(place.key));
		marker.on('mouseover', () => PlaceList.light(place.key, true));
		marker.on('mouseout', () => PlaceList.light(place.key, false));
		return {marker: marker, look: '', number: 0};
	}

	/// A ring around the place that the guide is telling about, or null for none. A place that is not on the map gets its icon too.
	function drawTold(telling) {
		if (!telling) {
			told = null;
			ring.remove();
			byId('toldAway').className = '';
			return;
		}
		const place = telling.place, known = Panel.places.find(other => other.marker.wikipedia_link === place.wikipedia_link || other.name === place.name);
		const spot = known || place, isPin = known && known.key === Panel.openedKey;
		told = {spot: [spot.lat, spot.lon], nm: telling.now.dist_nm};
		const html = known ? '' : markerSvg(place.filter, 'badge', SIZES.badge.width);
		ring.setLatLng(told.spot);
		ring.setIcon(L.divIcon({
			className: 'marker ring', iconSize: [RING, RING], iconAnchor: [RING / 2, RING / 2 + (isPin ? RING_ABOVE_PIN : 0)], html: html,
		}));
		ring.addTo(map);
		drawAway();
	}
	/// When that place is outside the map, or under the card: its distance at the edge, with an arrow towards it.
	function drawAway() {
		if (!told) return;
		const label = byId('toldAway'), spot = map.latLngToContainerPoint(told.spot), area = byId('map').getBoundingClientRect();
		const hidden = covered(), card = byId('telling').getBoundingClientRect(), cardTop = card.top - area.top;
		const isOutside = spot.x < 0 || spot.y < 0 || spot.x > area.width - hidden.right || spot.y > area.height - hidden.bottom;
		const isUnderCard = spot.y > cardTop && spot.y < cardTop + card.height && spot.x < card.right - area.left;
		label.className = isOutside || isUnderCard ? 'shown' : '';
		if (!isOutside && !isUnderCard) return;
		const beside = AWAY.buttons + 2 * AWAY.margin;
		const left = beside + AWAY.width / 2, top = beside + AWAY.height / 2;
		const right = area.width - Math.max(hidden.right, isGuideBookBeside() ? 0 : beside) - AWAY.margin - AWAY.width / 2;
		const bottom = cardTop - AWAY.margin - AWAY.height / 2;
		const middle = {x: (left + right) / 2, y: (top + bottom) / 2}, aside = spot.x - middle.x, down = spot.y - middle.y;
		const part = Math.min((right - left) / 2 / Math.abs(aside), (bottom - top) / 2 / Math.abs(down));
		const y = middle.y + down * part, isAtLeftEdge = aside * part <= (left - right) / 2, zoomOut = byId('zoomOut').getBoundingClientRect();
		const isBesideButtons = zoomOut.left < card.left && y - AWAY.height / 2 < zoomOut.bottom - area.top + AWAY.margin;
		const x = isAtLeftEdge && !isBesideButtons ? AWAY.margin + AWAY.width / 2 : middle.x + aside * part;
		label.style.left = (x - AWAY.width / 2) + 'px';
		label.style.top = (y - AWAY.height / 2) + 'px';
		label.innerHTML = '<svg class="i" viewBox="0 0 24 24"><path d="M5 12h14M13 6l6 6-6 6"/></svg><span>' + milesText(told.nm) + '</span>';
		label.firstChild.style.transform = 'rotate(' + Math.atan2(spot.y - y, spot.x - x) + 'rad)';
	}

	/// Moves the map just enough to show the place beside the guide book. Then it no longer follows the plane.
	function bringIntoView(place) {
		const before = map.getCenter(), hidden = covered();
		map.panInside([place.lat, place.lon], {
			paddingTopLeft: [MARGIN.left, MARGIN.top], paddingBottomRight: [MARGIN.right + hidden.right, MARGIN.bottom + hidden.bottom],
			animate: false,
		});
		if (!before.equals(map.getCenter())) follow(false);
	}
	function light(key, on) {
		const drawn = markers.get(key);
		if (drawn) drawn.marker.getElement().classList.toggle('lit', on);
	}
	/// Leaflet cannot see by itself that the map got another size, or was hidden.
	function measure() { map.invalidateSize({pan: false}); }

	byId('follow').onclick = () => follow(true);
	byId('range').onclick = () => {
		areRangesShown = !areRangesShown;
		byId('range').className = areRangesShown ? 'on' : '';
		drawRanges();
	};
	byId('zoomIn').onclick = () => map.zoomIn();
	byId('zoomOut').onclick = () => map.zoomOut();
	map.on('dragstart', () => follow(false));
	map.on('move', drawAway);
	map.on('zoomend', () => {
		if (!isPlaced) return;
		if (isFollowing) centre(map.getZoom());
		drawMarkers();
	});

	return {
		drawPlane: drawPlane, drawRanges: drawRanges, drawPlan: drawPlan, drawMarkers: drawMarkers, drawTold: drawTold, iconOf: iconOf,
		bringIntoView: bringIntoView, light: light, measure: measure,
		/// The window got another size, or the guide book came or went: another part of the map is free.
		freePartChanged: () => {
			measure();
			if (isPlaced && isFollowing) centre(map.getZoom());
			drawAway();
		},
	};
})();
