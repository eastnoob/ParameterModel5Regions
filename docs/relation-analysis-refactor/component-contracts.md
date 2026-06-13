# Component Contracts

## FurnitureProxySimplifier_v4

Role:

Proxy generator that simplifies each furniture branch into analysis proxy geometry while keeping a preview list and string metrics for diagnostics.

Inputs:

- `DataTree<GeometryBase> furnitureGeometry`
- `int proxyMode`
- `double inflateDistance`
- `double tolerance`
- `bool keepParts`

Outputs:

- `furnitureProxyGeometry`: `DataTree<GeometryBase>`
- `proxyPreview`: `List<GeometryBase>`
- `proxyMetrics`: `DataTree<string>`
- `warnings`: `List<string>`

DataTree path meaning:

The proxy output path is the same as the input `furnitureGeometry` branch path. The branch is treated as one furniture item or one grouped furniture source, depending on upstream wiring.

Notes:

Observed metric keys include `mode`, `sourceParts`, `proxyParts`, `keepParts`, `mode0Strategy`, and `bbox`. Geometry strategy depends on `proxyMode`, with branch-local bbox and mesh fallback behavior internal to the component.

## FurnitureFocusGraphGatedCanvasRegionGenerator_v4

Role:

Relation region generator that builds graph-gated canvas regions from focus and context furniture proxy packages.

Inputs:

- `DataTree<GeometryBase> focusFurnitureProxyGeometry`
- `DataTree<GeometryBase> contextFurnitureProxyGeometry`
- `double voxelSize`
- `double minRegionArea`
- `double distanceTolerance`
- `int maxVoxelCount`
- `bool includeHorizontal`
- `bool includeSideFaces`
- `bool includeBottom`
- `int regionIndexStart`

Outputs:

- `relationGeometry`: `DataTree<GeometryBase>`
- `regionWeights`: `DataTree<double>`
- `regionLabels`: `DataTree<string>`
- `boundaryPreview`: `List<GeometryBase>`
- `regionMetrics`: `DataTree<string>`
- `warnings`: `List<string>`

DataTree path meaning:

Raw generator output path is `{regionIndex; component}` where `regionIndex` starts from `regionIndexStart` and `component` is the local emitted surface/component index. The source focus/context relation is not fully encoded by the raw path; it is carried in metric strings such as `focusIndex`, `allowedContextIds`, and `graphFrontierSummary`.

Notes:

Metric keys observed in `EmitPendingRegions` include `generatorKind=graphGatedCanvas`, `focusIndex=0`, `allowedContextIds`, `graphFrontierSummary`, `regionKind`, `direction`, `normal`, `componentCellCount`, `area`, `weight`, `componentIndex`, `holeRowSpanCount`, `projectedFurnitureCount`, `rawCanvasArea`, `usedCoverageFallback`, `contactObstacleCount`, `visibleTargetCount`, `contactDepth`, `rectA`, and `rectB`. Runtime geometry output must be tested in GH before extracting the generator body.

## FurnitureFocusGraphVoxelRegionGenerator_v4

Role:

Plan-space graph voxel relation generator that emits focus/context relation regions from proxy geometry.

Inputs:

- `DataTree<GeometryBase> focusFurnitureProxyGeometry`
- `DataTree<GeometryBase> contextFurnitureProxyGeometry`
- `double voxelSize`
- `double minRegionArea`
- `double frontierRadius`
- `double distanceTolerance`
- `int regionIndexStart`

Outputs:

- `relationGeometry`: `DataTree<GeometryBase>`
- `regionWeights`: `DataTree<double>`
- `regionLabels`: `DataTree<string>`
- `graphPreview`: `List<GeometryBase>`
- `regionMetrics`: `DataTree<string>`
- `warnings`: `List<string>`

DataTree path meaning:

Raw generator output path is `{regionIndexStart; component}`. The component index is the local emitted region item. Focus/context ids are carried in metrics, not in the raw path.

Notes:

The node logs that graph ids are local to the node: focus is `0`, context branches start at `1`. Metric keys observed during record emission include `focusIndex`, `contextIndex`, `componentIndex`, `regionKind=graphVoxelPlan`, `normal=+Z`, `cellSize`, `cellCount`, `frontierCellCount`, `area`, `rawArea`, `weight`, and `frameMode`.

## RelationRegionPackageAdapter_v4

Role:

Adapter that converts raw relation generator output into a stable relation package path and metadata contract.

Inputs:

- `DataTree<GeometryBase> relationGeometry`
- `DataTree<double> regionWeights`
- `DataTree<string> regionLabels`
- `DataTree<string> regionMetrics`
- `double tolerance`

Outputs:

- `relationPackageGeometry`: `DataTree<GeometryBase>`
- `relationPackageWeights`: `DataTree<double>`
- `relationPackageLabels`: `DataTree<string>`
- `relationPackageMetrics`: `DataTree<string>`
- `relationPackagePreview`: `List<GeometryBase>`
- `warnings`: `List<string>`

DataTree path meaning:

Package output path is `{group; focus; context; region}`. `group` comes from the first segment of the source path or the source branch index. `focus` and `context` are resolved from `focusIndex` and `contextIndex` fields in labels or metrics. `region` is assigned per `{group; focus; context}` key.

Notes:

If focus/context ids cannot be resolved, the adapter emits `-1` fallback indices and logs a warning. Package labels include `kind=relationRegion`, `role=relation`, `source=region`, `component=RelationRegionPackageAdapter_v4`, `focusIndex`, `contextIndex`, `regionKind`, `normal`, `direction`, and `generatorKind`. Package metrics include `sourcePath`, `sourceItem`, `sourceWeight`, `focusIndex`, `contextIndex`, and `sourceMetrics`.

## RelationRegionVisibilityEvaluator_v4

Role:

Evaluator that samples relation region surfaces and classifies weighted visibility/legibility against a camera and context occluder geometry.

Inputs:

- `DataTree<GeometryBase> relationRegionGeometry`
- `DataTree<double> relationRegionWeights`
- `DataTree<string> relationRegionLabels`
- `DataTree<string> relationRegionMetrics`
- `List<GeometryBase> contextOccluderGeometry`
- `object camera`
- `double nThreshold`
- `double sampleSpacing`
- `int meshingQuality`
- `double rayTolerance`

Outputs:

- `relationVisibilityMetricNames`: `List<string>`
- `relationVisibilityMetrics`: `DataTree<double>`
- `relationVisibilityLabels`: `DataTree<string>`
- `relationVisiblePoints`: `DataTree<Point3d>`
- `relationBlockedPoints`: `DataTree<Point3d>`
- `relationBackfacePoints`: `DataTree<Point3d>`
- `relationPerspectiveFailPoints`: `DataTree<Point3d>`
- `relationOutOfFovPoints`: `DataTree<Point3d>`
- `warnings`: `List<string>`

DataTree path meaning:

The evaluator preserves the relation package path from its input. In the intended package contract this path is `{group; focus; context; region}`.

Notes:

Metric names are emitted in this order: `relationRegionBaselineWeight`, `relationRegionVisibleWeight`, `relationRegionLegibleWeight`, `relationRegionBlockedWeight`, `relationRegionBackfaceWeight`, `relationRegionPerspectiveFailWeight`, `relationRegionOutOfFovWeight`, `relationRegionVisibilityO`, `relationRegionLegibleRatio`, `relationRegionLegibilityP`, `relationRegionSampleCount`, `relationRegionVisibleSampleCount`, `relationRegionLegibleSampleCount`, `relationRegionBlockedSampleCount`, `relationRegionBackfaceSampleCount`, `relationRegionPerspectiveFailSampleCount`, `relationRegionOutOfFovSampleCount`, `relationRegionVisibleCellCount`. Camera and occluder behavior requires GH runtime testing because the component accepts a generic `object camera` and uses Rhino viewport/camera semantics internally.

## FurnitureRelationCuePipelineEvaluator_v4

Role:

Pipeline combiner that joins relation visibility metrics, relation labels/metrics, and silhouette occlusion metrics into cue-stage records.

Inputs:

- `List<string> relationVisibilityMetricNames`
- `DataTree<double> relationVisibilityMetrics`
- `DataTree<string> relationVisibilityLabels`
- `DataTree<string> relationRegionLabels`
- `DataTree<string> relationRegionMetrics`
- `List<string> silhouetteOcclusionMetricNames`
- `DataTree<double> silhouetteOcclusionMetrics`
- `DataTree<string> silhouetteOcclusionLabels`

Outputs:

- `relationCueMetricNames`: `List<string>`
- `relationCueMetrics`: `DataTree<double>`
- `relationCueLabels`: `DataTree<string>`
- `warnings`: `List<string>`

DataTree path meaning:

The pipeline preserves the relation visibility path. It expects `{group; focus; context; region}` when available. If the path is shorter, it resolves `focusIndex` and `contextIndex` from relation labels or relation metrics.

Notes:

Cue metric names are `focusVisibilityO`, `contextVisibilityO`, `furniturePairVisibilityO`, `relationRegionVisibilityO`, `relationRegionLegibleRatio`, `relationRegionLegibilityP`, `relationSemanticCue`, `relationAcquiredScore`, `relationRetentionScore`, `relationStageCode`, `hasFocusSilhouetteO`, and `hasContextSilhouetteO`. Labels use `semantic=relationCuePipeline` plus the stage name and component name.
