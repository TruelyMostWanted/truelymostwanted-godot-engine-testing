## What to take

| You want | Take |
|---|---|
| Things that need other things: skills, quests, technologies, recipes | A data file and [needs.gd](#the-shared-script), this page |
| A story that goes on step by step, waits and branches | [[Class-FlowGraph]], see [Flow graphs](Flow-Graphs) |
| The cheapest way on a map without positions | `AStar2D` with your own costs, [this page](#star-map) |
| Roads drawn in a 2D scene | [[Class-PathGraph2D]], see [Free paths in 2D](Free-Paths-In-2D) (planned) |
| Ways on painted tiles | [Tile map pathfinding](Tile-Map-Pathfinding) |

`FlowGraph` can also hold a skill tree, but it is made for a flow with one start. It warns that skills cannot be reached.
