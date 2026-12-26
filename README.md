# Traffic

A traffic game in the making, built in Unity 6. The first piece is the **Driver Lab**: a small street grid for building and tuning how individual drivers behave, before any city building.

## Maps

- **Street grid:** nine blocks, described below.
- **Figure eight:** one intersection joined to itself by two loops, with a pinch where two lanes become one.
- **City and highway:** six intersections joined to a divided highway by a diamond interchange: a crossroad from town goes over the highway on a bridge, with an off-ramp and an on-ramp on each side meeting it at a traffic light. Vehicles arrive at both ends of the highway and on two roads south of town, in waves, and leave the map the same ways.

- **Zones:** with the Zones tool, drag over squares of the grid to set them aside for homes (red), shops and offices (blue) or industry (yellow). Buildings go up on zoned squares within three squares of a street or an avenue. Each building stands at its road, one, two or three squares across, and the zoned squares behind it are its yard, so a home with two more squares behind it is one lot of one by three. What is built stays as it is when more is zoned or another road is laid; squares placed one at a time make small lots, and a block dragged out at once gets some big ones. Nothing is built on a square a road cuts into. Cars park at the front of each building on a short straight driveway, and turn left across the road into it and out of it where the road has only a painted line or a turning lane down the middle, waiting for a gap in the turning lane where there is one and otherwise in their own lane (and coming out across such a road in two goes, by way of the turning lane); a shop with a yard has a car park behind it, reached down one side, where visitors park in the bays; and a home's yard has a hedge round it. A lot that stands back from its road has one driveway and an apron across its front. A works has darker ground, a chimney stack with a little smoke, and tanks, containers, crates, drums and scrap about its yard. Houses have roofs in five colors. Zoning and the lots are saved with the drawing. While the traffic runs, a home whose people get about without much delay builds up: a house becomes town houses, and then a block of flats, with more cars each time. Shops and works build up as people reach them: a single shop becomes a block of a few floors and then a tall one, a shed becomes works and then a plant with chimneys, and a business that has grown draws more of the town's drives. A jammed street's buildings stay as they are, and homes grow a few at a time, stopping while the town as a whole is held up, so a town does not build itself into a jam. Click a building with the Zones tool or the Replace tool to pick another for its lot, from pictures of every building that fits that zone and size; it still builds up as the traffic runs, and you can pick again at each stage. To take zoning away, click a building or a zoned square with the bulldozer, or drag over zoned ground with it (roads under the drag are left alone); the Zones tool's Remove does the same.
- **Traffic map:** the Traffic switch on the toolbar (key H) colors every lane by how held up its traffic has been over the last half minute: green where it flows, through yellow and orange to red, and dark red where it stands; gray-blue where nobody has been lately, and purple where a wreck is in the way. A key to the colors stands in the corner while it is on.
- **Draw your own:** lay out roads by clicking. Building is kept simple for now: everything lands on a grid of 50 ft squares (25 to 500 ft on the tray), straight roads run along the grid or at 45 degrees, a road pointed anywhere else is laid in two pieces with a corner, and a curve is a quarter turn. The notes that follow about drawing at any angle describe the free drawing this replaces for the time being; it is still in the code (`RoadPen.Limited`). The road about to be built shows on the ground as itself: dark pavement at its real width with a line of light along each edge, arrows running along it the way its traffic will go, and a marker standing at each end. It turns red, with the reason, if it cannot be built. Where it will cross another road a pad of light marks the new intersection. A curve is a round arc that flows on from the road before it: click where it starts, click to point it (not needed when carrying on from a road end), then sweep it round and click where it ends. Roads that cross or touch make intersections, which get stop signs or a traffic light automatically; they may cross at a slant, down to 30 degrees. A road can be drawn in pieces as short as you like: pieces that carry on from one another become one road. Straight pieces of a street or avenue meet in a tight corner, as on a city block, so a grid can be laid out with the straight tool; a highway, or a corner with a curve in it, is swept round, and a corner with no room is refused. A road pointed too close beside a corner or an intersection for a junction of its own goes through it instead, and the picture on the ground shows where it will really go. Where a wide road carries on as a narrower one, its extra lanes end a little before they meet. A toolbar at the bottom holds the tools, each a button with its name under it (Road, Lanes, Signs, Move, Replace, Bulldoze, then Undo, Redo and Clear), a switch between day and night, a large Drive button, and above them a tray of road choices: straight or curve, and the kinds of road. A Street (25 mph) and an Avenue (40 mph) each come as one lane one-way, two lanes one-way, one lane each way and two lanes each way; a button beside each heading opens a list of what goes between the two directions (a painted line, a turning lane, grass, or trees). A Highway (65 mph) comes one-way with one to four lanes, or as two lanes each way with a median. Roads are built off lanes: every lane at a road end has a blue arrow, and a road started from one starts at that lane and carries it on, on a one-way road or a two-way one. The lanes left over keep their arrows, so a road can be split one lane at a time into a fork with no light, and a one-way road ended on a lane's ring is brought in to that lane. A white ring just beyond the end takes the road as a whole. A road that stops short is simply unfinished: it is painted to its end, and traffic turns round there across the yellow line. The game builds only the road picked on the toolbar: a road keeps the lanes it was drawn with whatever joins it, and a ramp merging in gets no lane of its own unless you add one with the Lanes tool. Pieces can be as short as 20 ft. A plus on either side of a road end carries the road on one lane wider on that side, and so does pulling a lane's arrow sideways; the tag on the road in hand says how many lanes it has. A one-way road runs the way it is drawn, except at a road end where the only lane left open runs the other way: a road started there and drawn away is turned round to bring traffic in to that lane, and its arrows show it before you click. Two single lanes can be brought back together as two lanes side by side: draw the two lanes on from the end of one, then run the other in to the lane left open. A corner too tight to round off is built as a bend. A one-way road started on a lane partway along a road peels off it as an exit, and one brought in to a lane merges into it. Pointing at any of them explains it. Each road has a price per meter: a white tag on the end of the road being drawn shows its price and length, and the total is at the top. A one-way road brought in alongside another road, on the right of that road's traffic, merges into it with a lane of its own that then ends; started on a road the same way, it peels off as an exit. The roundabout shape lays a ring: click its middle, pull out its size, click again. Roads crossing the ring join it and nobody stops for a light; traffic going round has the right of way. Roads can be built as bridges or tunnels, three levels each: they cross other roads without meeting them, need room at each end to climb or go down, and cost two to seven times as much. Replace changes a road to another kind where it lies, which is also how a road gains or loses lanes. The lane tool works on single lanes. Click a lane to pick it, and a card offers to add a lane on that side of the road or take one away, so a road can have any number of lanes each way up to four; for a lane that leads to a light or stop signs the card also has arrows for the ways it may go, which is how a lane is made a left-turn lane, a button to put a turning lane down the middle of a two-way road (on a road with a median, left-turn lanes in the median), and a button to run the lane the other way, which turns a one-way street round or makes it two-way. Drag along the side of a road to add a lane for just that part (room to pull over or pass, or, run to the end of the road, a lane to turn from). One-way roads that part or come together at a shallow angle do so lane to lane with no light, so a two-lane road can split into two single lanes that go different ways and merge back. The move tool drags a point, taking its roads with it, bends a road by its middle or pulls it straight again, and slides either end of an added lane along its road to make it longer or shorter. Snapping pulls a straight road into line with the roads it starts from (straight on, square, or halfway between). A grid can be switched on, with lines 33, 165, 330 or 660 ft apart: it shows on the ground, and every new point lands where two of its lines cross, so streets come out square and blocks the same size (330 ft is a city block at sixteen to the mile). The signs tool sets the rules, which follow Ohio's traffic law: click a lane, and a card sets what runs the intersection it leads to (a traffic light, a light with left arrows, stop signs all round, a stop or yield sign on that street only, or no signs at all) a no-turn-on-red sign for that road where a light runs the intersection, and the speed limit posted on its road, from 15 mph for an alley to 70 for a freeway in the country. While driving, a light can be put out from its intersection's panel: drivers then treat it as stop signs all round until it is mended. The map has an edge, shown as a broken line: a road run to the edge brings traffic in and lets it out, and a road that stops short of it is a dead end, marked with a red and white board, where traffic turns round across the road and comes back. A few cars drive around while you build; press Drive to let the full traffic in. Lots too deep in a block for a driveway of their own are reached by back alleys, which lay themselves along the lines between lots and are shared. On your own map the homes keep cars, parked on a driveway beside the house: each backs out to the road, drives to a shop or a place of work, parks there a while and drives home again, and the readouts show how many residents are out and how long a step of the traffic is taking.

## Look

The sun is low and warm, so trees, lamp posts and trucks throw long shadows. Roads have a lip of concrete along the edge, mown grass beside them, and street lamps along the avenues; wild flowers grow in drifts in the open. Traffic lights and the bars at the stop lines glow. Every vehicle has working lights, kept small: brake lights when it slows, turn signals before a lane change or a turn (each on its own beat, and not every driver bothers), hazard lights after a crash. Press K, or the Day button on the toolbar, for night: the street lamps come on, and every vehicle has headlights and tail lights.

## Puzzles

Six so far. Each starts with roads coming in at the edges of an empty square, traffic that wants to get from some of them to others, and a budget. Build roads to join every route, press Drive, and the level is solved once enough journeys have been finished. Stars go by how little the traffic was held up.

- **First Link:** join two streets.
- **Four Corners:** four roads, everyone going everywhere. A crossroads works; a roundabout works better.
- **On and Off:** get traffic between a highway and a side road with an exit and a merge.
- **Over or Through:** join two roads across a busy avenue without stopping it.
- **The River:** a river down the middle and everyone wants to cross. A road drawn across water becomes a bridge, at twice the price.
- **Past the Market:** two streets a straight road would join, and a market off to one side that wants 25 vehicles past its count point in the first four minutes. The road has to go by way of it.

A **count point** counts the vehicles that pass a spot on a road, both ways and in every lane. The Count tool (key C) puts one on any road of your own map: its number stands over it while the traffic runs, and its card can give it a goal, so many vehicles before a clock runs out. The clock starts when you press Drive and counts down over the point: green if the vehicles get by in time, red if the clock runs out first. In a puzzle, running out of time ends the attempt, and a card offers to run the traffic again.

## Driver Lab

A three-by-three grid of streets where each road and intersection tests something different:

- **Center:** a traffic light with left-turn arrows. Main St arrives with a left-turn pocket, two through lanes and a right-turn pocket, and allows U-turns. Center Ave has a left-turn pocket and does not allow U-turns.
- **West and south:** plain traffic lights, where left turns give way to oncoming traffic.
- **East and north:** all-way stops.
- **Around the edge:** roads with one or two lanes each way, a right lane that ends, a left lane that ends, and a road that gains a lane.

Every car drives itself:

- follows the car ahead, keeping a time gap (Intelligent Driver Model)
- reacts late, by its own reaction time
- changes lanes when it gains something and the gap is safe, gets into the right lane for its next turn, and merges out of a lane that ends
- obeys lights, arrows and stop signs, and waits for a gap before turning across traffic
- brakes too hard when someone cuts it off
- turns right on red after stopping, when there is a gap
- crashes if all that fails: a fender bender holds both drivers up briefly, and a hard hit leaves wrecks that block the road until they are towed. Other drivers go round a wreck where they can and slow down to look

Special drivers stand out in a loud color and upset everyone around them:

- **Maniac:** speeds, tailgates, weaves, and pushes through red lights. Drivers with a green brake hard and freeze for a moment.
- **School bus:** stops along quieter streets to take children on. Traffic behind it waits, and so does traffic coming the other way, unless the road has four lanes or more.
- **Left-lane camper:** sits in the left lane a few mph under the limit. Everyone else has to go round on the right. Ordinary drivers do the opposite: slower traffic keeps right, and moves over when someone faster comes up behind.
- **Slowpoke:** far under the limit with a huge gap.
- **On phone:** keeps looking away, so reacts very late and sits at green lights.
- **Drunk:** cannot hold a lane or a speed. Other drivers hang back and will not pass.

The game opens on a title screen, with a town going about its day behind it: Build your own world, Puzzles, Test tracks, Settings and Quit. Settings has the window and its size, graphics (Low, High, Epic), the size of the interface, volumes for everything, music and sound effects, and the keys, any of which can be changed. There is sound: building has its own (a road laid, a refusal, a bulldozer), traffic hums, and horns, tires, a school bus stopping and crashes are heard when the view is close to where they happen, louder the closer it is. Birds by day, crickets by night, and a little music. All of it is made in code; a recording dropped in `Assets/Resources/Audio` under a sound's name replaces it. In the game, Esc or the Menu button on the top bar opens the pause menu.

Controls: add cars, pick or tune the driver for new cars, click a car to inspect and retune it live, click an intersection to change how it is controlled, force a cut-in, pause, step and change speed (1, 2, 4 or 10 times, on the toolbar or keys 1 to 4). Hold the right mouse button and drag to move the view, scroll to zoom, and hold the middle button (or press Q and E) to turn it; W, A, S, D and the arrow keys also move it, and N puts north back up. The left button is only for building and picking things.

Tools without the trip to the toolbar: a right-click with nothing in hand, or the space bar, opens the tools in a ring round the pointer; push toward one and click. Over a road, the middle of the ring builds more of that road's kind (so does Alt and a click); over a building, it opens the pictures of what else could stand there (Alt and a click again), and a road you are halfway through is kept while you choose. Undo keeps it too: it steps the road in hand back a stretch at a time. Clear keeps it as well, to be drawn on from where it had got to, and so does taking up another tool: a white pin marks where the road waits, and the road tool carries on with it (right-click or Esc, with the road tool out, lets go of it). It is still there when you come back from Drive. Every tool also has a key, printed in the corner of its button: 1, 2, 3 for a straight road, a curve and a roundabout, L lanes, T signs, Z zones (again for the next zone), M move, R replace, B bulldoze, Tab for the next kind of road, Page Up and Page Down for bridges and tunnels, K night, and Enter to open the roads to traffic or go back to building.

## A Windows app, without the editor

In Unity, with Play stopped, choose **Traffic > Build Windows App** from the menu bar. After a few minutes a folder opens with `Traffic.exe` in it (`Build\Windows`); double-click that to play, with Unity closed. Or, with the project closed in Unity, double-click `Build-Windows.bat` in the project folder, which does the same from the command line. Build again after each `git pull` to get the changes. The app keeps its own saved drawing, apart from the one made in the editor.

## Art

The motorcycle, the big box truck, the semi with its box and tank trailers, and the school bus are built in code from boxes and drums; the trucks carry the names and slogans of made-up companies. The cars, delivery trucks and rocks are from [Kenney's](https://www.kenney.nl) Car Kit and Nature Kit, and the ground, asphalt, concrete and gravel textures are built from photo scans by [ambientCG](https://ambientcg.com). All are public domain (CC0). Buildings are from Kenney's City Kits (Suburban, Commercial, Industrial; CC0), with the kinds those lack made in code to match (`Tools/BakeArt/made.py`: row houses and towers of homes, gas stations, places to eat, offices, workshops and factories). Trees and bushes are shaped in code and covered with a foliage texture. The sources are in `Art/`; `Tools/BakeArt/bake.py` converts them into the one file the game loads. Motorcycles, roads, signals and the interface are drawn by code.

## Run it

Open the folder in Unity Hub (Add, then Add project from disk) with Unity 6000.6.3f1 and press Play. Everything is created by code, so any scene works.

## Check it without Unity

With the .NET 8 SDK installed:

```bash
dotnet test Tools/SimTests
```

```bash
dotnet build Tools/LabCompile
```

The first runs the simulation tests. The second type-checks all scripts against older Unity reference assemblies.

```bash
dotnet run --project Tools/UiPreview toolbar.html
```

This draws the toolbar in each of its states, and every icon, to a web page. Give it a second file name and it also writes a page measuring how many clicks and how much pointer travel everyday jobs take, by toolbar, by the wheel and by keys.

```bash
dotnet run --project Tools/MapPreview map.html
```

This plays some sixty things a player might build (crossings, corners, ramps, roundabouts, roads changing width) through the road pen and draws what comes of each, with a few minutes of traffic run over it and the result underneath.
