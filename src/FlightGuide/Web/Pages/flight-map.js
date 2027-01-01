// The map of the Flight page: Leaflet with the aircraft, its ranges, the line of the flight plan and the places. FlightMapView.razor calls these functions.
window.FlightMap = (() => {
  const FIRST_ZOOM = 11;
  const DOTS_BELOW_ZOOM = 10;            // zoomed out further than this, every place is a small dot (only the selected one keeps its pin)
  const EXPLORE_FROM_ZOOM = 8;           // the app finds nothing further out than this
  const EXPLORE_BADGES_FROM_ZOOM = 12;
  const EXPLORE_WAIT_MS = 400;           // once you stop scrolling
  const NM_IN_METRES = 1852, EARTH_NM = 3440.065;
  const SIZES = {pin: [32, 40], badge: [26, 26], dot: [12, 12]};
  const FADED = 0.6;
  const YELLOW_GLOW = 'drop-shadow(0 0 3px #e0a100) drop-shadow(0 0 2px #e0a100)';      // around your picks, as in the sim's panel

  let map, page, plane, ranges, planEdge, planLine, exploreTimer, latestExplore = 0;
  let now = null;                        // what the app sent last: {map, selectedKey}
  let explored = [];
  const markers = new Map();             // key -> {marker, look, place}

  const keyOf = place => place.list + '|' + place.name;

  function create(element, flightMapView) {
    page = flightMapView;
    plane = null; now = null; explored = []; markers.clear();
    // No view until the sim says where you are: until then no tiles are loaded.
    map = L.map(element, {minZoom: 3, maxZoom: 17});
    L.tileLayer('/tiles/{z}/{x}/{y}.png', {
      minZoom: 3, maxZoom: 17, keepBuffer: 4,
      attribution: '© <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener">OpenStreetMap</a> contributors'}).addTo(map);
    map.attributionControl.setPrefix(false);
    planEdge = L.polyline([], {color: '#fff', weight: 7, interactive: false}).addTo(map);      // it keeps the line apart from the roads
    planLine = L.polyline([], {color: '#7b2fd0', weight: 4, interactive: false}).addTo(map);
    ranges = L.layerGroup().addTo(map);
    map.on('dragstart', () => page.invokeMethodAsync('Dragged'));
    map.on('zoomend', () => { if (now) drawPlaces(); });
    map.on('moveend', () => { clearTimeout(exploreTimer); exploreTimer = setTimeout(explore, EXPLORE_WAIT_MS); });
    new ResizeObserver(() => map?.invalidateSize()).observe(element);
  }

  /// Once a second: where the plane is, and the places of the list.
  function update(flight, selectedKey, isFollowing, showsRanges) {
    if (flight.lat == null) return forget();
    now = {flight, selectedKey};
    const here = [flight.lat, flight.lon];
    if (!plane) {
      plane = L.marker(here, {icon: planeIcon(), interactive: false, keyboard: false, zIndexOffset: 5000}).addTo(map);
      map.setView(here, FIRST_ZOOM);
    }
    plane.setLatLng(here);
    plane.getElement().firstElementChild.style.transform = `rotate(${flight.heading ?? 0}deg)`;
    if (isFollowing) map.panTo(here, {animate: false});
    drawPlaces();
    drawPlan(flight.flightPlan);
    drawRanges(showsRanges);
  }

  /// The sim is gone: take the plane and the places off until it is back.
  function forget() {
    if (!plane) return;
    plane.remove(); plane = null; now = null; explored = [];
    for (const {marker} of markers.values()) marker.remove();
    markers.clear();
    ranges.clearLayers();
    drawPlan([]);
  }

  function planeIcon() {
    return L.divIcon({className: '', iconSize: [34, 34],
      html: '<svg viewBox="0 0 24 24" width="34" height="34"><path d="M12 2l7 18-7-4-7 4z" fill="#c2410c" stroke="#fff" stroke-width="1.5" stroke-linejoin="round"/></svg>'});
  }

  function drawPlaces() {
    const listed = now.flight.places;
    const shown = new Set(listed.flatMap(place => [place.id, place.name]));
    const others = explored.filter(place => !shown.has(place.id) && !shown.has(place.name));
    const wanted = new Map([...others, ...listed].map(place => [keyOf(place), place]));
    for (const [key, {marker}] of markers) if (!wanted.has(key)) { marker.remove(); markers.delete(key); }
    for (const [key, place] of wanted) drawPlace(key, place);
  }

  function drawPlace(key, place) {
    const isSelected = key === now.selectedKey, isOffRoute = place.list === 'recommendations' || place.list === 'explore';
    const look = lookOf(place, isSelected);
    let entry = markers.get(key);
    if (!entry) {
      entry = {marker: L.marker([place.lat, place.lon], {icon: iconOf(place, look), keyboard: false}), look};
      entry.marker.bindTooltip(nameOf(place), {direction: 'top'});
      entry.marker.on('click', () => page.invokeMethodAsync('Picked', markers.get(key).place));
      entry.marker.addTo(map);
      markers.set(key, entry);
    }
    entry.place = place;
    entry.marker.setLatLng([place.lat, place.lon]);
    if (entry.look !== look) {
      entry.marker.setIcon(iconOf(place, look));
      entry.look = look;
    }
    entry.marker.setOpacity(isOffRoute && !isSelected ? FADED : 1);
    entry.marker.getElement().style.filter = place.list === 'your_picks' ? YELLOW_GLOW : '';
    entry.marker.setZIndexOffset(isSelected ? 10000 : isOffRoute ? -500 : place.wikipedia ? 100 : 0);
  }

  /// As an element, because Leaflet shows a text as HTML and anyone can put HTML in a name on OpenStreetMap.
  function nameOf(place) {
    const name = document.createElement('span');
    name.textContent = place.name;
    return name;
  }

  /// A pin when selected, a badge when the place has an article (and the map is zoomed in), else a dot. Your picks always have their badge.
  function lookOf(place, isSelected) {
    if (isSelected) return 'pin';
    if (place.list === 'your_picks') return 'badge';
    const badgesFrom = place.list === 'explore' ? EXPLORE_BADGES_FROM_ZOOM : DOTS_BELOW_ZOOM;
    return place.wikipedia && map.getZoom() >= badgesFrom ? 'badge' : 'dot';
  }

  function iconOf(place, look) {
    const [width, height] = SIZES[look];
    const anchor = look === 'pin' ? height : height / 2;         // the tip of a pin is at the bottom
    return L.icon({iconUrl: `/markers/${look}/${place.filter ?? 'other'}.svg`, iconSize: [width, height],
      iconAnchor: [width / 2, anchor], tooltipAnchor: [0, -anchor]});
  }

  /// Asks the app for the places of your tour in the part of the map you see.
  async function explore() {
    if (!now) return;
    const mine = ++latestExplore, view = map.getBounds(), zoom = map.getZoom();
    const found = zoom < EXPLORE_FROM_ZOOM ? []
      : await page.invokeMethodAsync('Explore', view.getSouth(), view.getWest(), view.getNorth(), view.getEast(), zoom);
    if (mine !== latestExplore || !now) return;      // you scrolled on meanwhile, or the sim is gone
    explored = found;
    drawPlaces();
  }

  /// The toolbar panel reads the plan from the GPS. Without the panel there is no line.
  function drawPlan(points) {
    const spots = points.map(point => [point.latitude, point.longitude]);
    planEdge.setLatLngs(spots);
    planLine.setLatLngs(spots);
  }

  function drawRanges(isShown) {
    ranges.clearLayers();
    if (!isShown) return;
    const {lat, lon, track, course, ranges: size} = now.flight;
    L.circle([lat, lon], {radius: size.aroundNm * NM_IN_METRES, color: '#c2410c', weight: 1.5, fillOpacity: 0.04, interactive: false}).addTo(ranges);
    L.polygon(strip(lat, lon, track, size.trackAheadNm, size.trackWidthNm), {color: '#2c84db', weight: 1.5, fillOpacity: 0.12, interactive: false}).addTo(ranges);
    if (course != null) L.polygon(strip(lat, lon, course, size.courseAheadNm, size.courseWidthNm), {color: '#7a5410', weight: 1.5, dashArray: '5 5', fillOpacity: 0.05, interactive: false}).addTo(ranges);
  }

  /// A strip ahead of the plane: length nm along the bearing, half a width to each side.
  function strip(lat, lon, bearing, lengthNm, halfWidthNm) {
    const left = destination(lat, lon, bearing - 90, halfWidthNm), right = destination(lat, lon, bearing + 90, halfWidthNm);
    return [left, destination(...left, bearing, lengthNm), destination(...right, bearing, lengthNm), right];
  }

  /// The spot this far from here on this bearing (degrees, nautical miles).
  function destination(lat, lon, bearing, nm) {
    const rad = Math.PI / 180, d = nm / EARTH_NM, b = bearing * rad, p1 = lat * rad, l1 = lon * rad;
    const p2 = Math.asin(Math.sin(p1) * Math.cos(d) + Math.cos(p1) * Math.sin(d) * Math.cos(b));
    const l2 = l1 + Math.atan2(Math.sin(b) * Math.sin(d) * Math.cos(p1), Math.cos(d) - Math.sin(p1) * Math.sin(p2));
    return [p2 / rad, l2 / rad];
  }

  return {
    create,
    update,
    moveTo: (lat, lon) => map.panTo([lat, lon]),
    showInTheList: id => document.getElementById(id)?.scrollIntoView({block: 'nearest', behavior: 'smooth'}),
    remove() { clearTimeout(exploreTimer); map.remove(); map = null; now = null; },
  };
})();
