// An imitation of the sim for the tests: a clock that only moves when the test lets it, a GPS with a plan, and the sim's calls and answers.
// The page's gps.js asks the add-on's FlightGuidePanel.js, and that asks this. Runs in Jint (PanelScripts.cs), not in a browser.

// ----- time
let now = 0;
let timers = [];                              // {id, at, action}, the first one next
let lastTimer = 0;
function setTimeout(action, milliseconds) {
	timers.push({id: ++lastTimer, at: now + (milliseconds || 0), action: action});
	timers.sort((a, b) => a.at - b.at || a.id - b.id);
	return lastTimer;
}
function runNextTimer() {
	const timer = timers.shift();
	now = timer.at;
	timer.action();
}
function wait(milliseconds) { return new Promise(resolve => setTimeout(resolve, milliseconds)); }

// ----- the page and the add-on, and the messages between them
const toPage = [];                            // the page's and the add-on's listeners to messages
const panelWindow = {postMessage: question => setTimeout(() => panel.heard(question), 0)};
const window = {
	parent: panelWindow,
	addEventListener: (name, listener) => { if (name === 'message') toPage.push(listener); },
	customElements: {define: (tag, type) => { panel = Object.create(type.prototype); panel.page = page; panel.sim = null; }},
};
const page = {contentWindow: {postMessage: answer => toPage.forEach(listener => listener({source: panelWindow, data: answer}))}};
let panel = null;
class TemplateElement {}
function checkAutoload() {}

// ----- the elements of the page: only what the scripts put in them
const elementsOfPage = {};                    // by their id
const document = {
	getElementById: id => elementsOfPage[id] = elementsOfPage[id] || document.createElement(),
	createElement: () => ({
		children: [],
		appendChild(child) { this.children.push(child); },
		style: {},
		setAttribute: () => {},
		removeChild(child) { this.children = this.children.filter(other => other !== child); },
		insertAdjacentHTML: () => {},
		set innerHTML(text) { this.children = []; },
		set src(address) { setTimeout(() => this.onload(), 0); },           // an image
	}),
	createTextNode: text => ({textContent: text}),
};
function textsOf(node) { return [node.textContent].concat(...(node.children || []).map(textsOf)).filter(Boolean); }
/// The button, or the row that you can press, that starts with this text.
function buttonIn(node, text) {
	if (node.onclick && textsOf(node).join('').indexOf(text) === 0) return node;
	return (node.children || []).map(child => buttonIn(child, text)).find(Boolean);
}

// ----- places and points
const PLACES = {
	'Kinderdijk': {lat: 51.8833, lon: 4.6365}, 'Huis Doorn': {lat: 52.0314, lon: 5.3385}, 'Rijksmuseum': {lat: 52.36, lon: 4.8852},
	'Zandvoort': {lat: 52.37, lon: 4.53},                // past Schiphol
	'Volendam': {lat: 52.4953, lon: 5.0706}, 'Dom Tower': {lat: 52.0907, lon: 5.1214},
	'Near Dom Tower': {lat: 52.0934, lon: 5.1214},       // 0.16 nm from it
	'Beside Dom Tower': {lat: 52.0908, lon: 5.1225},     // 75 metres from it
	'Beside PAM': {lat: 52.334, lon: 5.093},
};
const WAYPOINTS = {'EH|PAM': {lat: 52.3347, lon: 5.0922}, 'EH|AMS': {lat: 52.3329, lon: 4.7055}, 'K1|AMS': {lat: 40, lon: -90}, 'EH|EHAM': {lat: 52.3081, lon: 4.7642}};
const NO_ICAO = {type: '', region: '', airport: '', ident: ''};
function icao(ident, type, region) { return {type: type || 'W', region: region === undefined ? 'EH' : region, airport: '', ident: ident}; }
function waypoint(ident, type, via) { return {fixIcao: icao(ident, type), via: via || '', hasLatLon: false, name: ''}; }
/// The GPS rounds a spot a little and forgets the name.
function placeInPlan(name) {
	return {fixIcao: NO_ICAO, via: '', hasLatLon: true, lat: PLACES[name].lat + .0001, lon: PLACES[name].lon - .0001, name: ''};
}
function place(name) { return {name: name, lat: PLACES[name].lat, lon: PLACES[name].lon}; }

// ----- the GPS
const gps = {
	plan: null,
	next: 0,                                  // the enroute point it flies to
	plane: {lat: 52.0378, lon: 5.0897},
	paused: false,                            // then it has not worked out a distance
	takesPlans: true,
	loses: '',                                // the waypoint or airport it cannot load from a plan it gets
	sent: [],                                 // every plan it got
};
function setPlan(enroute, destination, departure) {
	const airport = ident => ident ? icao(ident, 'A', '') : NO_ICAO;      // a plan gives an airport without its region
	gps.plan = {enroute: enroute, departureAirport: airport(departure), destinationAirport: airport(destination)};
	gps.next = 0;
}
/// The names of our places and the codes of the waypoints, to compare with.
function planText() {
	return gps.plan.enroute.map(point => point.hasLatLon
		? Object.keys(PLACES).find(name => Math.abs(PLACES[name].lat - point.lat) < .0005 && Math.abs(PLACES[name].lon - point.lon) < .0005) || 'spot'
		: point.fixIcao.ident).join(', ');
}
function isLost(code) { return gps.loses !== '' && code.ident === gps.loses; }
function takePlan(route) {
	gps.sent.push(route);
	if (!gps.takesPlans) return;
	const straightTo = route.enroute.findIndex(point => point.isPpos);
	gps.plan = Object.assign({}, route, {enroute: route.enroute.filter(point => !point.isPpos && !isLost(point.fixIcao))});
	if (isLost(route.destinationAirport)) gps.plan.destinationAirport = NO_ICAO;
	gps.next = straightTo < 0 ? 0 : straightTo;
}
function spotOfNext() {
	const point = gps.plan.enroute[gps.next];
	if (!point) return gps.plan.destinationAirport.ident ? WAYPOINTS['EH|' + gps.plan.destinationAirport.ident] : null;
	return point.hasLatLon ? point : WAYPOINTS['EH|' + point.fixIcao.ident];
}
const SimVar = {
	GetSimVarValue: name => {
		if (name === 'PLANE LATITUDE') return gps.plane.lat;
		if (name === 'PLANE LONGITUDE') return gps.plane.lon;
		const next = spotOfNext();
		if (!next || gps.paused) return 0;
		return name === 'GPS WP DISTANCE' ? distanceNm(gps.plane, next) : bearing(gps.plane, next);
	},
};

// ----- the sim's calls and answers
/// When question n gets its number and its answer: after how many milliseconds; answers: how often (0 is never).
let timing = () => ({number: 5, answer: 30, answers: 1});
let areWaypointsSilent = false;
let questions = 0;
const listeners = {};
function copy(value) { return JSON.parse(JSON.stringify(value)); }
function RegisterViewListener(name, whenThere) {
	const events = {};
	listeners[name] = events;
	setTimeout(whenThere, 50);
	return {on: (event, listener) => { events[event] = listener; }, call: (call, details) => call === 'REQUEST_AVIONICS_ROUTE' ? askForPlan(events) : sendPlan(details)};
}
function askForPlan(events) {
	const id = ++questions, when = timing(id), route = copy(gps.plan);
	for (let i = 0; i < when.answers; i++) setTimeout(() => events.AvionicsRouteRequestResponse(route, id), when.answer + i);
	return new Promise((resolve, reject) => setTimeout(() => when.fails ? reject(new Error('The call failed')) : resolve(id), when.number));
}
function sendPlan(route) {
	takePlan(copy(route));
	return Promise.resolve();
}
const FACILITY_EVENT = {A: 'SendAirport', V: 'SendVor', N: 'SendNdb', W: 'SendIntersection'};
const Coherent = {
	call: (call, asked) => {
		const found = Object.assign({}, asked, {region: asked.region || 'EH'}), spot = WAYPOINTS[found.region + '|' + found.ident];
		if (!areWaypointsSilent) setTimeout(() => listeners.JS_LISTENER_FACILITY[FACILITY_EVENT[asked.type]]({icaoStruct: found, lat: spot.lat, lon: spot.lon}), 20);
	},
};
