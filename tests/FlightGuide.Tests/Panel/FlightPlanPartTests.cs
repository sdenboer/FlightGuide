namespace FlightGuide.Tests.Panel;

/// <summary>What the panel shows of the flight plan (plan.js): the numbers, the buttons under the open place, and why a button did nothing.</summary>
public class FlightPlanPartTests
{
    /// <summary>The page around it: a press waits until the GPS has answered.</summary>
    private const string Page = """
        const refresh = () => FlightPlan.giveNumbers();
        const inRoute = () => { refresh(); return FlightPlan.placesInRoute().map(place => place.name).join(', '); };
        const shown = name => textsOf(FlightPlan.partFor(placeOnMap(name)) || {}).join(', ');
        const undoOf = name => FlightPlan.undoButton(placeOnMap(name));
        const icon = name => undoOf(name) ? 'Undo icon' : 'no icon';
        const press = (name, text) => buttonIn(FlightPlan.partFor(placeOnMap(name)), text).onclick();
        const undo = name => undoOf(name).onclick();
        const readPlan = async () => { FlightPlan.read(); await wait(1000); };
        """;

    private const string Stand = """
        const performance = {now: () => now};
        const problems = [];
        const reportProblem = text => problems.push(text);
        const sentToTheApp = [], nextPoints = [];
        const post = (address, body) => { sentToTheApp.push(address + ' ' + spotsOf(body.points)); nextPoints.push(body.next); return Promise.resolve(); };
        const spotsOf = points => points.map(point => point.lat.toFixed(2) + ' ' + point.lon.toFixed(2)).join(', ');
        const placeOnMap = name => Object.assign(place(name), {key: 'around|' + name, list: 'around'});
        const Panel = {
            status: {flight: flying, map: {lat: gps.plane.lat, lon: gps.plane.lon, speed_kt: 90, mag_var: 2}},
            places: ['Kinderdijk', 'Huis Doorn', 'Volendam'].map(placeOnMap),
            draw: () => {},
        };
        """;

    private readonly PanelScripts panel = new();

    public FlightPlanPartTests()
    {
        panel.Execute(Stand);
        panel.LoadFromPage("elements.js");
        panel.LoadFromPage("plan.js");
    }

    private string Run(string steps) => panel.Run(Page + steps);

    [Fact]
    public void Our_places_are_in_the_order_of_the_plan_each_once()
    {
        Assert.Equal("Volendam, Kinderdijk", Run("""
            setPlan([placeInPlan('Volendam'), waypoint('PAM'), placeInPlan('Kinderdijk'), placeInPlan('Volendam')], 'EHAM');
            await readPlan();
            return inRoute();
            """));
    }

    [Theory]
    [InlineData("setPlan([]);", "Go now ~19 min")]
    [InlineData("setPlan([waypoint('PAM')], 'EHAM');", "Add ~12 min, Go now ~21 min")]
    [InlineData("setPlan([waypoint('PAM')], 'EHAM'); gps.paused = true;", "Add")]
    public void The_buttons_fit_your_plan(string plan, string expected)
    {
        Assert.Equal(expected, Run($$"""
            {{plan}}
            await readPlan();
            return shown('Zandvoort');
            """));
    }

    [Fact]
    public void A_place_75_metres_from_an_added_one_can_be_added_too()
    {
        Assert.Equal("no icon, then Undo icon, 2 stops of ours", Run("""
            setPlan([placeInPlan('Dom Tower')], 'EHAM');
            await readPlan();
            const before = icon('Beside Dom Tower');
            press('Beside Dom Tower', 'Add');
            await wait(5000);
            return before + ', then ' + icon('Beside Dom Tower') + ', ' + gps.plan.enroute.length + ' stops of ours';
            """));
    }

    [Fact]
    public void A_place_beside_your_own_waypoint_is_not_shown_as_added()
    {
        Assert.StartsWith("Add ", Run("""
            setPlan([waypoint('PAM')], 'EHAM');
            await readPlan();
            return shown('Beside PAM');
            """));
    }

    [Fact]
    public void Add_and_Undo()
    {
        Assert.Equal("Sending… | Undo icon | Volendam | after Undo: no icon", Run("""
            setPlan([waypoint('PAM')], 'EHAM');
            await readPlan();
            press('Volendam', 'Add');
            const sending = shown('Volendam');
            await wait(5000);
            const added = shown('Volendam') + icon('Volendam'), route = inRoute();
            undo('Volendam');
            await wait(5000);
            return [sending, added, route, 'after Undo: ' + inRoute() + icon('Volendam')].join(' | ');
            """));
    }

    [Theory]
    [InlineData("gps.paused = true;", "Unpause first, then try again")]
    [InlineData("gps.plane = {lat: 53, lon: 7}; spotOfNext = () => ({lat: 50, lon: 7});", "Not possible during this leg of your plan.")]
    [InlineData("gps.plan.departureAirport = icao('EHAM', 'A', ''); gps.plane = {lat: 53, lon: 7}; spotOfNext = () => ({lat: 50, lon: 7});", "Not possible during this leg of EHAM–EHAM.")]
    [InlineData("gps.plan.enroute.push(waypoint('XYZZY')); areWaypointsSilent = true;", "The sim can't find XYZZY of your plan")]
    [InlineData("gps.takesPlans = false;", "Your GPS didn't take it")]
    [InlineData("gps.loses = 'PAM';", "Your GPS lost a part of your plan. Check it there.")]
    [InlineData("timing = () => ({number: 5, answers: 0});", "Your GPS doesn't answer")]
    public void It_says_why_a_button_did_nothing(string problem, string expected)
    {
        Assert.Equal(expected + ", logged 1", Run($$"""
            setPlan([waypoint('PAM')], 'EHAM');
            await readPlan();
            {{problem}}
            press('Volendam', 'Add');
            await wait(20000);
            return shown('Volendam') + ', logged ' + problems.length;
            """));
    }

    [Theory]
    [InlineData("setPlan([]);", "Your GPS has no plan now. Open this place again to start one.", "spot, Volendam to ")]
    [InlineData("setPlan([waypoint('PAM')]);", "Your GPS has no destination now. Open this place again to go on without it.", "Volendam, PAM to ")]
    public void A_plan_or_destination_that_is_suddenly_gone_is_not_replaced_until_you_open_the_place_again(string change, string why, string expected)
    {
        Assert.Equal($"{why} | sent 0 | then {expected}", Run($$"""
            setPlan([waypoint('PAM')], 'EHAM');
            await readPlan();
            {{change}}
            press('Volendam', 'Add');
            await wait(1000);
            const refused = [shown('Volendam'), 'sent ' + gps.sent.length];
            FlightPlan.placeOpened();
            await wait(1000);
            press('Volendam', 'Go now');
            await wait(5000);
            return refused.concat('then ' + planText() + ' to ' + gps.plan.destinationAirport.ident).join(' | ');
            """));
    }

    [Theory]
    [InlineData("id === 3 ? {number: 5, answer: 7000, answers: 1} : {number: 5, answer: 30, answers: 1}", "", 0)]
    [InlineData("id >= 3 ? {number: 5, answers: 0} : {number: 5, answer: 30, answers: 1}", "Your GPS doesn't answer. Check your plan there.", 1)]
    public void After_sending_a_GPS_may_be_slow_once_but_not_silent(string timingOfQuestion, string expected, int logged)
    {
        Assert.Equal($"{expected}, logged {logged}", Run($$"""
            setPlan([waypoint('PAM')], 'EHAM');
            await readPlan();
            timing = id => {{timingOfQuestion}};
            press('Volendam', 'Add');
            await wait(60000);
            return shown('Volendam') + ', logged ' + problems.length;
            """));
    }

    [Fact]
    public void Nothing_is_sent_when_the_next_waypoint_is_in_the_plan_twice()
    {
        const string Why = "Next waypoint is in your plan twice. Activate the right leg in your GPS.";
        Assert.Equal($"{Why} | logged , GPS: {Why} | sent 0", Run("""
            setPlan([waypoint('PAM'), placeInPlan('Kinderdijk'), waypoint('PAM')], 'EHAM');
            await readPlan();
            press('Volendam', 'Add');
            await wait(20000);
            return [shown('Volendam'), 'logged ' + problems.join('; '), 'sent ' + gps.sent.length].join(' | ');
            """));
    }

    [Fact]
    public void A_slow_reading_from_before_a_press_does_not_bring_the_old_plan_back()
    {
        Assert.Equal("Volendam, then Volendam", Run("""
            setPlan([waypoint('PAM')], 'EHAM');
            await readPlan();
            timing = id => ({number: 5, answer: id === 2 ? 5500 : 30, answers: 1});
            FlightPlan.read();
            press('Volendam', 'Add');
            await wait(4000);
            const before = inRoute();
            await wait(4000);
            return before + ', then ' + inRoute();
            """));
    }

    [Fact]
    public void A_silent_GPS_is_asked_one_question_at_a_time_and_logged_once()
    {
        Assert.Equal("Kinderdijk, logged 1, questions 6", Run("""
            setPlan([placeInPlan('Kinderdijk')], 'EHAM');
            await readPlan();
            timing = () => ({number: 5, answers: 0});
            for (let second = 0; second < 50; second++) {
                FlightPlan.readWhenOld();
                await wait(1000);
            }
            return inRoute() + ', logged ' + problems.length + ', questions ' + questions;
            """));
    }

    [Fact]
    public void A_place_you_added_stays_when_the_guide_book_no_longer_has_it()
    {
        Assert.Equal("Volendam, 27 nm · 357° · 18 min", Run("""
            setPlan([waypoint('PAM')], 'EHAM');
            await readPlan();
            press('Volendam', 'Add');
            await wait(5000);
            const missing = FlightPlan.placesMissingFrom([]);
            return missing.map(place => place.name + ', ' + place.where);
            """));
    }

    [Fact]
    public void The_line_goes_from_the_departure_past_every_point_to_the_destination_and_the_app_gets_it_too()
    {
        const string Line = "52.31 4.76, 52.33 5.09, 51.88 4.64, 52.31 4.76";
        Assert.Equal($"{Line} | /api/flight-plan {Line}", Run("""
            setPlan([waypoint('PAM'), placeInPlan('Kinderdijk')], 'EHAM', 'EHAM');
            await readPlan();
            return spotsOf(FlightPlan.line()) + ' | ' + sentToTheApp.join('; ');
            """));
    }

    [Fact]
    public void The_app_gets_the_point_you_fly_to_counted_from_the_departure()
    {
        Assert.Equal("52.31 4.76, 52.33 5.09, 52.31 4.76 | next: 1", Run("""
            setPlan([waypoint('PAM')], 'EHAM', 'EHAM');
            await readPlan();
            return spotsOf(FlightPlan.line()) + ' | next: ' + nextPoints.join(', ');
            """));
    }

    [Fact]
    public void The_line_follows_Add_and_Undo()
    {
        Assert.Equal("52.33 5.09, 52.50 5.07, 52.31 4.76 | 52.33 5.09, 52.31 4.76 | the app got 3", Run("""
            setPlan([waypoint('PAM')], 'EHAM');
            await readPlan();
            press('Volendam', 'Add');
            await wait(5000);
            const added = spotsOf(FlightPlan.line());
            undo('Volendam');
            await wait(5000);
            return [added, spotsOf(FlightPlan.line()), 'the app got ' + sentToTheApp.length].join(' | ');
            """));
    }

    [Theory]
    [InlineData("setPlan([placeInPlan('Huis Doorn')], 'EHAM');", "press('Volendam', 'Add');")]
    [InlineData("setPlan([placeInPlan('Huis Doorn'), placeInPlan('Volendam')], 'EHAM');", "undo('Volendam');")]
    public void While_a_place_is_sent_the_buttons_of_the_other_places_are_off(string plan, string pressed)
    {
        Assert.Equal("Sending… | off: true,true | later off: false,false", Run($$"""
            {{plan}}
            await readPlan();
            const isOff = () => [buttonIn(FlightPlan.partFor(placeOnMap('Kinderdijk')), 'Add').disabled, undoOf('Huis Doorn').disabled];
            {{pressed}}
            const during = [shown('Volendam'), 'off: ' + isOff()];
            await wait(5000);
            return during.concat('later off: ' + isOff()).join(' | ');
            """));
    }

    [Fact]
    public void Two_presses_at_once_send_one_change()
    {
        Assert.Equal("sent 1", Run("""
            setPlan([waypoint('PAM')], 'EHAM');
            await readPlan();
            const add = buttonIn(FlightPlan.partFor(placeOnMap('Volendam')), 'Add');
            add.onclick();
            add.onclick();
            await wait(20000);
            return 'sent ' + gps.sent.length;
            """));
    }

    [Theory]
    [InlineData("")]
    [InlineData("gps.takesPlans = false;")]
    public void A_flight_that_ends_while_sending_does_not_bring_its_plan_back(string problem)
    {
        Assert.Equal("", Run($$"""
            setPlan([waypoint('PAM')], 'EHAM');
            await readPlan();
            {{problem}}
            press('Volendam', 'Add');
            await wait(500);
            FlightPlan.forget();
            await wait(20000);
            return spotsOf(FlightPlan.line());
            """));
    }

    [Fact]
    public void The_next_flight_starts_without_the_old_plan()
    {
        Assert.Equal("", Run("""
            setPlan([placeInPlan('Kinderdijk')], 'EHAM');
            await readPlan();
            FlightPlan.forget();
            return inRoute() + spotsOf(FlightPlan.line());
            """));
    }
}
