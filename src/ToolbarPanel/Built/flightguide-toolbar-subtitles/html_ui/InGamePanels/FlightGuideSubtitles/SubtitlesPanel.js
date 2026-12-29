/// The subtitles window: a frame around the page that FlightGuide serves (FlightGuide\Web\subtitles). It loads the page the same way as
/// FlightGuidePanel.js, but shares no file with it: each window can be installed alone.
const PAGE_ADDRESS = 'http://127.0.0.1:47801';
const TRY_AGAIN_MS = 5000;

class FlightGuideSubtitlesPanel extends TemplateElement {
	connectedCallback() {
		super.connectedCallback();
		this.page = document.getElementById('SubtitlesPage');
		this.frame = this.querySelector('ingame-ui');
		this.frame.addEventListener('panelActive', () => this.open());
		this.frame.addEventListener('panelInactive', () => this.close());
		window.addEventListener('message', event => { if (event.origin === PAGE_ADDRESS && event.data.hello) this.pageIsThere(); });
	}
	/// Loads the page until it says hello: FlightGuide can be started after the window is opened.
	open() {
		const load = () => { this.page.src = PAGE_ADDRESS + '/subtitles/index.html'; };
		clearInterval(this.trying);
		load();
		this.trying = setInterval(load, TRY_AGAIN_MS);
	}
	/// Without the page nothing is asked any more.
	close() {
		clearInterval(this.trying);
		this.page.src = '';
		this.frame.classList.remove('isPageThere');
	}
	pageIsThere() {
		clearInterval(this.trying);
		this.frame.classList.add('isPageThere');
	}
}
window.customElements.define('ingamepanel-flightguide-subtitles', FlightGuideSubtitlesPanel);
checkAutoload();
