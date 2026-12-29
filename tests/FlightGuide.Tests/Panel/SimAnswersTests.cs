namespace FlightGuide.Tests.Panel;

/// <summary>The add-on's questions to the sim: its answers can come early, late, twice, in another order or never.</summary>
public class SimAnswersTests
{
    private const string Sim = """
        const sim = new SimAnswers();
        const length = plan => plan.enroute.length;
        const kept = () => sim.earlyRoutes.size + sim.waiting.length + sim.numbersAwaited;
        const planOf = count => setPlan(Array(count).fill(0).map(() => placeInPlan('Kinderdijk')));
        """;

    private readonly PanelScripts panel = new();

    private string Run(string steps) => panel.Run(Sim + steps);

    [Theory]
    [InlineData(60, 5)]
    [InlineData(5, 60)]
    [InlineData(20, 20)]
    public void The_plan_can_come_before_or_after_the_number_of_the_question(int number, int answer)
    {
        Assert.Equal("2, kept 0", Run($$"""
            timing = () => ({number: {{number}}, answer: {{answer}}, answers: 1});
            planOf(2);
            return length(await sim.route()) + ', kept ' + kept();
            """));
    }

    [Fact]
    public void Two_questions_at_once_each_get_their_own_answer()
    {
        Assert.Equal("2 and 1, kept 0", Run("""
            timing = id => id === 1 ? {number: 5, answer: 300, answers: 1} : {number: 100, answer: 20, answers: 1};
            planOf(2);
            const first = sim.route();
            await wait(60);
            planOf(1);
            const second = sim.route();
            return length(await first) + ' and ' + length(await second) + ', kept ' + kept();
            """));
    }

    [Theory]
    [InlineData("answer: 30, answers: 0")]
    [InlineData("answer: 7000, answers: 1")]
    public void An_answer_that_never_comes_or_comes_too_late_is_given_up_and_forgotten(string answer)
    {
        Assert.Equal("The sim did not answer, kept 0, the next one has 1", Run($$"""
            timing = id => id === 1 ? {number: 5, {{answer}}} : {number: 5, answer: 30, answers: 1};
            planOf(2);
            const problem = await sim.route().catch(error => error.message);
            await wait(3000);
            const left = kept();
            planOf(1);
            return problem + ', kept ' + left + ', the next one has ' + length(await sim.route());
            """));
    }

    [Fact]
    public void An_answer_that_comes_twice_is_used_once()
    {
        Assert.Equal("1 and 2, kept 0", Run("""
            timing = id => ({number: id === 1 ? 40 : 5, answer: 20, answers: 2});
            planOf(1);
            const first = await sim.route();
            planOf(2);
            const second = await sim.route();
            await wait(100);
            return length(first) + ' and ' + length(second) + ', kept ' + kept();
            """));
    }

    [Fact]
    public void A_call_that_fails_leaves_nothing_behind()
    {
        Assert.Equal("The call failed, kept 0", Run("""
            timing = () => ({number: 40, answer: 5, answers: 1, fails: true});
            planOf(1);
            return await sim.route().catch(error => error.message) + ', kept ' + kept();
            """));
    }

    [Fact]
    public void A_plan_for_someone_else_is_not_kept()
    {
        Assert.Equal("kept 0", Run("""
            planOf(1);
            await sim.route();
            listeners.JS_LISTENER_PLANNEDROUTE.AvionicsRouteRequestResponse(gps.plan, 99999);
            return 'kept ' + kept();
            """));
    }

    [Fact]
    public void Two_thousand_readings_are_all_right_and_leave_nothing_behind()
    {
        Assert.Equal("2000 right, kept 0", Run("""
            timing = id => ({number: 1 + id * 13 % 50, answer: 1 + id * 7 % 50, answers: 1});
            let right = 0;
            for (let i = 0; i < 2000; i++) {
                planOf(i % 9);
                if (length(await sim.route()) === i % 9) right++;
            }
            return right + ' right, kept ' + kept();
            """));
    }

    [Fact]
    public void A_waypoint_with_the_same_name_in_another_region_is_another_one()
    {
        Assert.Equal("52.3329,40,52.3081, kept 0", Run("""
            const spots = await Promise.all([sim.spot(icao('AMS', 'V')), sim.spot(icao('AMS', 'V', 'K1')), sim.spot(icao('EHAM', 'A', ''))]);
            return spots.map(spot => spot.lat) + ', kept ' + kept();
            """));
    }

    [Fact]
    public void A_waypoint_that_the_sim_does_not_know_is_given_up()
    {
        Assert.Equal("The sim did not answer, kept 0", Run("""
            areWaypointsSilent = true;
            return await sim.spot(icao('PAM')).catch(error => error.message) + ', kept ' + kept();
            """));
    }
}
