namespace FlightGuide.Tests.Panel;

/// <summary>
/// A place into the GPS's flight plan and out again: gps.js of the page, through the add-on, with an imitation GPS. Most of these went
/// wrong once in the sim.
/// </summary>
public class FlightPlanTests
{
    /// <summary>What the page does for the buttons Add, Go now and Undo.</summary>
    private const string Buttons = """
        const add = async (name, flight = flying) => {
            const plan = await Gps.read(flight), best = Gps.bestPosition(plan, place(name), gps.plane);
            return Gps.add(plan, best.position, place(name), gps.plane);
        };
        const goNow = async (name, flight = flying) => {
            const plan = await Gps.read(flight);
            return Gps.add(plan, plan.next, place(name), gps.plane);
        };
        const undo = async (name, flight = flying) => Gps.remove(await Gps.read(flight), place(name));
        """;

    private readonly PanelScripts panel = new();

    private string Run(string steps) => panel.Run(Buttons + steps);

    [Fact]
    public void Add_puts_the_place_where_it_makes_the_way_the_least_longer()
    {
        Assert.Equal("PAM, Volendam, AMS", Run("""
            setPlan([waypoint('PAM'), waypoint('AMS', 'V')], 'EHAM');
            await add('Volendam');
            return planText();
            """));
    }

    [Fact]
    public void Go_now_puts_the_place_first_and_the_GPS_flies_straight_to_it()
    {
        Assert.Equal("PAM, Kinderdijk, AMS; flies to 1, sent straight to 1", Run("""
            setPlan([waypoint('PAM'), waypoint('AMS', 'V')], 'EHAM');
            gps.next = 1;
            const plan = await goNow('Kinderdijk');
            return planText() + '; flies to ' + plan.next + ', sent straight to ' + gps.sent[0].enroute.findIndex(point => point.isPpos);
            """));
    }

    [Fact]
    public void Another_Go_now_goes_before_the_first()
    {
        Assert.Equal("Huis Doorn, Kinderdijk, PAM", Run("""
            setPlan([waypoint('PAM')], 'EHAM');
            await goNow('Kinderdijk');
            await goNow('Huis Doorn');
            return planText();
            """));
    }

    [Fact]
    public void On_the_ground_the_GPS_is_not_told_to_fly_straight_to_a_later_stop()
    {
        Assert.Equal("PAM, Volendam, AMS; -1", Run("""
            setPlan([waypoint('PAM'), waypoint('AMS', 'V')], 'EHAM', 'EHAM');
            await add('Volendam', parked);
            return planText() + '; ' + gps.sent[0].enroute.findIndex(point => point.isPpos);
            """));
    }

    [Fact]
    public void On_the_ground_the_departure_procedure_comes_before_the_place()
    {
        Assert.Equal("Kinderdijk, PAM, AMS; TEST1; -1", Run("""
            setPlan([waypoint('PAM'), waypoint('AMS', 'V')], 'EHAM', 'EHAM');
            gps.plan.departure = 'TEST1';
            await goNow('Kinderdijk', parked);
            return planText() + '; ' + gps.plan.departure + '; ' + gps.sent[0].enroute.findIndex(point => point.isPpos);
            """));
    }

    [Fact]
    public void On_the_ground_the_airway_after_the_departure_stays()
    {
        Assert.Equal("L620", Run("""
            setPlan([waypoint('PAM', 'W', 'L620'), waypoint('AMS', 'V')], 'EHAM', 'EHAM');
            gps.plan.departure = 'TEST1';
            await add('Volendam', parked);
            return gps.plan.enroute[0].via;
            """));
    }

    [Fact]
    public void An_airway_is_sent_by_its_name_only()
    {
        Assert.Equal("L620", Run("""
            setPlan([waypoint('AMS', 'V'), waypoint('PAM', 'W', 'L620.PAM')]);
            await add('Rijksmuseum');
            return gps.plan.enroute[2].via;
            """));
    }

    [Fact]
    public void Without_a_plan_it_starts_where_you_are_and_Undo_leaves_nothing()
    {
        Assert.Equal("spot, Rijksmuseum; flies to 1; after Undo: ''", Run("""
            setPlan([]);
            const plan = await goNow('Rijksmuseum');
            const added = planText();
            await undo('Rijksmuseum');
            return added + '; flies to ' + plan.next + "; after Undo: '" + planText() + "'";
            """));
    }

    [Fact]
    public void Undo_takes_only_that_place_out()
    {
        Assert.Equal("PAM, Huis Doorn, AMS to EHAM", Run("""
            setPlan([waypoint('PAM'), placeInPlan('Kinderdijk'), placeInPlan('Huis Doorn'), waypoint('AMS', 'V')], 'EHAM');
            await undo('Kinderdijk');
            return planText() + ' to ' + gps.plan.destinationAirport.ident;
            """));
    }

    [Fact]
    public void Undo_keeps_your_own_waypoint_on_the_same_spot()
    {
        Assert.Equal("PAM", Run("""
            setPlan([waypoint('PAM'), placeInPlan('Beside PAM')], 'EHAM');
            await undo('Beside PAM');
            return planText();
            """));
    }

    [Fact]
    public void Undo_of_a_place_you_passed_twice_keeps_your_next_stop()
    {
        Assert.Equal("PAM, AMS; flies to 0", Run("""
            setPlan([placeInPlan('Kinderdijk'), placeInPlan('Kinderdijk'), waypoint('PAM'), waypoint('AMS', 'V')], 'EHAM');
            gps.next = 2;
            const plan = await undo('Kinderdijk');
            return planText() + '; flies to ' + plan.next;
            """));
    }

    [Fact]
    public void Undo_sends_nothing_when_you_took_the_place_out_in_the_GPS_yourself()
    {
        Assert.Equal("PAM, AMS; sent 0", Run("""
            setPlan([waypoint('PAM'), waypoint('AMS', 'V')], 'EHAM');
            await undo('Kinderdijk');
            return planText() + '; sent ' + gps.sent.length;
            """));
    }

    [Theory]
    [InlineData("setPlan([waypoint('PAM')], 'EHAM');", "PAM, Zandvoort to EHAM")]
    [InlineData("setPlan([waypoint('PAM'), waypoint('EHAM', 'A')]);", "PAM, Zandvoort, EHAM to ")]
    public void A_place_past_the_airport_goes_before_it_also_when_the_airport_is_an_ordinary_waypoint(string plan, string expected)
    {
        Assert.Equal(expected, Run($$"""
            {{plan}}
            await add('Zandvoort');
            return planText() + ' to ' + gps.plan.destinationAirport.ident;
            """));
    }

    [Fact]
    public void A_place_never_goes_halfway_an_airway()
    {
        Assert.Equal("Rijksmuseum, AMS, PAM", Run("""
            setPlan([waypoint('AMS', 'V'), waypoint('PAM', 'W', 'L620')]);
            await add('Rijksmuseum');
            return planText();
            """));
    }

    [Fact]
    public void The_airport_at_the_end_has_no_region_in_the_plan_and_is_still_found()
    {
        Assert.Equal("52.3081", Run("""
            setPlan([], 'EHAM');
            return (await Gps.read(flying)).stops[0].lat;
            """));
    }

    [Fact]
    public void The_next_stop_is_where_the_distance_and_the_bearing_of_the_GPS_point()
    {
        Assert.Equal("0,1,2,3", Run("""
            setPlan([waypoint('PAM'), placeInPlan('Kinderdijk'), waypoint('AMS', 'V')], 'EHAM');
            const found = [];
            for (gps.next = 0; gps.next < 4; gps.next++) found.push((await Gps.read(flying)).next);
            return found;
            """));
    }

    [Fact]
    public void A_waypoint_you_pass_during_a_slow_reading_is_not_the_next_stop()
    {
        Assert.Equal("1", Run("""
            setPlan([waypoint('PAM'), waypoint('AMS', 'V')], 'EHAM');
            timing = () => ({number: 5, answer: 4000, answers: 1});
            setTimeout(() => { gps.next = 1; }, 2000);
            return (await Gps.read(flying)).next;
            """));
    }

    [Fact]
    public void Two_places_close_together_are_told_apart()
    {
        Assert.Equal("0,1", Run("""
            setPlan([placeInPlan('Dom Tower'), placeInPlan('Near Dom Tower')], 'EHAM');
            const found = [(await Gps.read(flying)).next];
            gps.next = 1;
            found.push((await Gps.read(flying)).next);
            return found;
            """));
    }

    [Fact]
    public void Without_a_distance_from_a_paused_GPS_the_next_stop_is_unknown()
    {
        Assert.Equal("-1, distance: false", Run("""
            setPlan([waypoint('PAM')], 'EHAM');
            gps.paused = true;
            const plan = await Gps.read(flying);
            return plan.next + ', distance: ' + plan.hasDistance;
            """));
    }

    [Fact]
    public void The_same_spot_twice_makes_the_next_stop_unknown()
    {
        Assert.Equal("-1", Run("""
            setPlan([placeInPlan('Kinderdijk'), placeInPlan('Kinderdijk')], 'EHAM');
            return (await Gps.read(flying)).next;
            """));
    }

    [Fact]
    public void A_parked_plane_starts_at_the_first_stop()
    {
        Assert.Equal("0", Run("""
            setPlan([waypoint('PAM')], 'EHAM');
            gps.paused = true;
            return (await Gps.read(parked)).next;
            """));
    }

    [Fact]
    public void Before_a_round_trip_the_first_stop_is_next_although_the_GPS_points_at_the_airport()
    {
        Assert.Equal("0; PAM, Volendam, AMS", Run("""
            setPlan([waypoint('PAM'), waypoint('AMS', 'V')], 'EHAM', 'EHAM');
            gps.next = 2;
            gps.plane = {lat: 52.313, lon: 4.766};
            const next = (await Gps.read(parked)).next;
            await add('Volendam', parked);
            return next + '; ' + planText();
            """));
    }

    [Fact]
    public void A_GPS_that_does_not_take_the_plan_is_a_problem()
    {
        Assert.Equal("Error: The GPS did not take the plan", Run("""
            setPlan([waypoint('PAM')], 'EHAM');
            gps.takesPlans = false;
            return add('Kinderdijk');
            """));
    }

    [Fact]
    public void A_place_that_is_in_the_plan_is_not_added_again()
    {
        Assert.Equal("Kinderdijk, PAM; sent 0", Run("""
            setPlan([placeInPlan('Kinderdijk'), waypoint('PAM')], 'EHAM');
            await add('Kinderdijk');
            return planText() + '; sent ' + gps.sent.length;
            """));
    }

    [Theory]
    [InlineData("AMS")]
    [InlineData("EHAM")]
    public void A_GPS_that_loses_a_point_of_the_plan_is_a_problem(string lost)
    {
        Assert.Equal("Error: The GPS lost a part of the plan", Run($$"""
            setPlan([waypoint('PAM'), waypoint('AMS', 'V')], 'EHAM');
            gps.loses = '{{lost}}';
            return add('Kinderdijk');
            """));
    }

    [Fact]
    public void A_GPS_that_keeps_a_stop_once_that_was_there_twice_in_a_row_lost_nothing()
    {
        Assert.Equal("PAM, Volendam, Kinderdijk", Run("""
            setPlan([waypoint('PAM'), placeInPlan('Kinderdijk'), placeInPlan('Kinderdijk')], 'EHAM');
            const plan = await Gps.read(flying), adding = Gps.add(plan, 1, place('Volendam'), gps.plane);
            await wait(100);
            gps.plan.enroute.pop();
            await adding;
            return planText();
            """));
    }

    [Fact]
    public void A_reading_that_was_under_way_while_the_plan_was_sent_gives_the_plan_from_before()
    {
        Assert.Equal("before: false, after: true", Run("""
            setPlan([waypoint('PAM')], 'EHAM');
            const plan = await Gps.read(flying);
            timing = id => ({number: 5, answer: id === 2 ? 4000 : 30, answers: 1});
            const underWay = Gps.read(flying);
            const added = await Gps.add(plan, 0, place('Kinderdijk'), gps.plane);
            const has = reading => Gps.positionOf(reading, place('Kinderdijk')) >= 0;
            return 'before: ' + has(await underWay) + ', after: ' + has(added);
            """));
    }

    [Fact]
    public void The_page_ignores_an_answer_to_the_page_before_it()
    {
        Assert.Equal("1", Run("""
            setPlan([waypoint('PAM')]);
            const reading = Gps.read(flying);
            page.contentWindow.postMessage({id: 1, answer: {enroute: [], destinationAirport: NO_ICAO}});
            return (await reading).stops.length;
            """));
    }
}
