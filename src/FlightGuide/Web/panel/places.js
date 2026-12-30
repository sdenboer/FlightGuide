// Distances and directions, and the places of the guide book. The page runs in the sim's browser, Chrome 49 from 2016: see README.md.
const EARTH_NM = 3440.065, RADIANS = Math.PI / 180;
const SLOWEST_FOR_MINUTES_KT = 30;          // slower than this you are not on your way yet

function distanceNm(from, to) {
	return EARTH_NM * Math.acos(Math.min(1, Math.sin(from.lat * RADIANS) * Math.sin(to.lat * RADIANS)
		+ Math.cos(from.lat * RADIANS) * Math.cos(to.lat * RADIANS) * Math.cos((to.lon - from.lon) * RADIANS)));
}
function bearing(from, to) {
	const turn = (to.lon - from.lon) * RADIANS, lat1 = from.lat * RADIANS, lat2 = to.lat * RADIANS;
	return Math.atan2(Math.sin(turn) * Math.cos(lat2), Math.cos(lat1) * Math.sin(lat2) - Math.sin(lat1) * Math.cos(lat2) * Math.cos(turn)) / RADIANS;
}
/// The spot this many miles from a point, on this bearing.
function spotFrom(from, direction, nm) {
	const far = nm / EARTH_NM, lat1 = from.lat * RADIANS;
	const lat2 = Math.asin(Math.sin(lat1) * Math.cos(far) + Math.cos(lat1) * Math.sin(far) * Math.cos(direction * RADIANS));
	const turn = Math.atan2(Math.sin(direction * RADIANS) * Math.sin(far) * Math.cos(lat1), Math.cos(far) - Math.sin(lat1) * Math.sin(lat2));
	return {lat: lat2 / RADIANS, lon: from.lon + turn / RADIANS};
}
/// "7 min" at your speed, or '' while you are not on your way.
function minutesText(nm, plane) {
	return plane.speed_kt >= SLOWEST_FOR_MINUTES_KT ? Math.max(1, Math.round(nm / plane.speed_kt * 60)) + ' min' : '';
}
/// "2.4 nm", or "25 nm" from ten miles on.
function milesText(nm) { return (nm < 10 ? nm.toFixed(1) : Math.round(nm)) + ' nm'; }
/// "12 nm · 318° · 7 min": the magnetic heading to fly, or the true one, marked T, when the sim gives no variation. FlightGuide says it for the
/// places of the guide book (WayThere.cs); this is for a place that is only in your flight plan.
function wayText(place, plane) {
	const nm = distanceNm(plane, place);
	const isMagnetic = typeof plane.mag_var === 'number', variation = isMagnetic ? plane.mag_var : 0;
	const heading = Math.round((bearing(plane, place) - variation + 720) % 360) || 360;
	const headingText = ('00' + heading).slice(-3) + '°' + (isMagnetic ? '' : 'T');
	return [milesText(nm), headingText, minutesText(nm, plane)].filter(Boolean).join(' · ');
}
/// The places of every list, in order, from what /api/status says.
function placesOf(status) {
	const onMap = new Set(status.map.places.map(keyOf));      // the guide book can be a moment newer than the map: then a place has no spot yet
	const shown = [].concat(...status.groups.map(group => group.places));
	return shown.filter(place => onMap.has(place.key)).map(place => ({
		key: place.key, list: place.marker.list, name: place.marker.name, lat: place.marker.lat, lon: place.marker.lon,
		marker: place.marker, about: place.about, where: whereOf(place, status.voice_chat.voice.telling), fitsTour: place.fits_tour,
	}));
}
/// The place being told about is as far away as its card says. The lists measure in their own way, such as along your course.
function whereOf(place, telling) {
	const isTold = telling && telling.place.wikipedia_link && telling.place.wikipedia_link === place.marker.wikipedia_link;
	return isTold ? place.where.replace(/^[\d.]+ nm/, milesText(telling.now.dist_nm)) : place.where;
}
function keyOf(marker) { return marker.list + '|' + marker.name; }
