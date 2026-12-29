/// The toolbar window: a frame around the page that FlightGuide serves, and the page's way to the sim. A change here needs a restart of the
/// sim, a change in the page does not, so everything that can be in the page is there (FlightGuide\Web\panel).
const PAGE_ADDRESS = 'http://127.0.0.1:47801';
const TRY_AGAIN_MS = 5000, LONGEST_WAIT_FOR_SIM_MS = 6000;
const LOAD_CALLS = {A: 'LOAD_AIRPORT_FROM_STRUCT', V: 'LOAD_VOR_FROM_STRUCT', N: 'LOAD_NDB_FROM_STRUCT', W: 'LOAD_INTERSECTION_FROM_STRUCT'};
const FACILITY_EVENTS = ['SendAirport', 'SendVor', 'SendNdb', 'SendIntersection'];
const ONLY_THE_BASICS = 0;                   // of an airport: without its runways and procedures

/// The sim's list of plans and its list of airports and waypoints.
class SimAnswers {
	constructor() {
		this.waiting = [];                   // {isAnswer, resolve}
		this.earlyRoutes = new Map();        // question number -> plan, only while a question has no number yet
		this.numbersAwaited = 0;
		this.routes = this.listener('JS_LISTENER_PLANNEDROUTE', listener =>
			listener.on('AvionicsRouteRequestResponse', (route, requestId) => {
				if (this.numbersAwaited > 0) this.earlyRoutes.set(requestId, route);
				this.arrived({route: route, requestId: requestId});
			}));
		this.facilities = this.listener('JS_LISTENER_FACILITY', listener =>
			FACILITY_EVENTS.forEach(name => listener.on(name, facility => this.arrived({facility: facility}))));
	}
	/// A listener can only be used once the sim says it is there.
	listener(name, whenThere) {
		return new Promise(resolve => {
			const listener = RegisterViewListener(name, () => { whenThere(listener); resolve(listener); });
		});
	}
	arrived(event) {
		this.waiting = this.waiting.filter(question => {
			if (!question.isAnswer(event)) return true;
			question.resolve(event);
			return false;
		});
	}
	next(isAnswer) {
		return new Promise((resolve, reject) => {
			const question = {isAnswer: isAnswer, resolve: resolve};
			this.waiting.push(question);
			setTimeout(() => {
				this.waiting = this.waiting.filter(other => other !== question);
				reject(new Error('The sim did not answer'));
			}, LONGEST_WAIT_FOR_SIM_MS);
		});
	}
	/// The plan of the GPS in the plane. Its answer can be here before the sim has said which number the question got.
	route() {
		const stopAwaiting = () => { if (--this.numbersAwaited === 0) this.earlyRoutes.clear(); };
		this.numbersAwaited++;
		return this.routes.then(listener => listener.call('REQUEST_AVIONICS_ROUTE')).then(id => {
			const early = this.earlyRoutes.get(id);
			stopAwaiting();
			return early || this.next(event => event.requestId === id).then(event => event.route);
		}, problem => {
			stopAwaiting();
			throw problem;
		});
	}
	send(route) { return this.routes.then(listener => listener.call('SEND_ROUTE_TO_AVIONICS', route)); }
	/// Where an airport or waypoint is.
	spot(icao) {
		return this.facilities.then(() => {
			// A plan gives an airport without its region, the answer has it.
			const isSameRegion = other => !icao.region || other.region === icao.region;
			const isSame = other => other.type === icao.type && isSameRegion(other) && other.airport === icao.airport && other.ident === icao.ident;
			const answer = this.next(event => event.facility && event.facility.icaoStruct && isSame(event.facility.icaoStruct));
			if (icao.type === 'A') Coherent.call(LOAD_CALLS.A, icao, ONLY_THE_BASICS);
			else Coherent.call(LOAD_CALLS[icao.type], icao);
			return answer.then(event => ({lat: event.facility.lat, lon: event.facility.lon}));
		});
	}
	/// Where the point is that the GPS flies to now: how far from the plane, and on which true bearing.
	nextPoint() {
		return Promise.resolve({
			nm: SimVar.GetSimVarValue('GPS WP DISTANCE', 'nautical miles'),
			bearing: SimVar.GetSimVarValue('GPS WP TRUE BEARING', 'degrees'),
			plane: {lat: SimVar.GetSimVarValue('PLANE LATITUDE', 'degrees'), lon: SimVar.GetSimVarValue('PLANE LONGITUDE', 'degrees')},
		});
	}
}

class FlightGuidePanel extends TemplateElement {
	connectedCallback() {
		super.connectedCallback();
		this.page = document.getElementById('FlightGuidePage');
		this.frame = this.querySelector('ingame-ui');
		this.sim = null;                     // made at the first question
		this.frame.addEventListener('panelActive', () => this.open());
		this.frame.addEventListener('panelInactive', () => this.close());
		window.addEventListener('message', event => { if (event.origin === PAGE_ADDRESS) this.heard(event.data); });
	}
	/// Loads the page until it says hello: FlightGuide can be started after the panel is opened.
	open() {
		const load = () => { this.page.src = PAGE_ADDRESS + '/panel/index.html'; };
		clearInterval(this.trying);
		load();
		this.trying = setInterval(load, TRY_AGAIN_MS);
	}
	close() {
		clearInterval(this.trying);
		this.page.src = '';
		this.frame.classList.remove('isPageThere');
	}
	heard(message) {
		if (message.hello) {
			clearInterval(this.trying);
			this.frame.classList.add('isPageThere');
			return;
		}
		const reply = details => this.page.contentWindow.postMessage(Object.assign({id: message.id}, details), PAGE_ADDRESS);
		// The sim's own objects cannot be sent in a message, so what is in them is copied.
		Promise.resolve().then(() => this.ask(message)).then(answer => reply({answer: JSON.parse(JSON.stringify(answer === undefined ? null : answer))}))
			.catch(problem => reply({problem: String(problem && problem.message || problem)}));
	}
	ask(message) {
		this.sim = this.sim || new SimAnswers();
		switch (message.question) {
			case 'route': return this.sim.route();
			case 'send': return this.sim.send(message.details);
			case 'spot': return this.sim.spot(message.details);
			case 'next': return this.sim.nextPoint();
			default: return Promise.reject(new Error('Unknown question: ' + message.question));
		}
	}
}
window.customElements.define('ingamepanel-flightguide', FlightGuidePanel);
checkAutoload();
