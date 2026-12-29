// The questions to FlightGuide on the PC, which also serves this page (FlightGuide\Web\PageServer.cs).
function getJson(address) {
	return fetch(address).then(answer => readAnswer(address, answer));
}
function post(address, body) {
	return fetch(address, {method: 'POST', body: JSON.stringify(body)}).then(answer => readAnswer(address, answer));
}
function readAnswer(address, answer) {
	if (!answer.ok) throw new Error(address + ' answered ' + answer.status);
	return answer.json();
}
/// Writes it in FlightGuide's log. A report that fails is not reported again: with FlightGuide off that would go on forever.
function reportProblem(text) {
	post('/api/page-error', {problem: 'Toolbar panel' + text}).catch(() => {});
}
