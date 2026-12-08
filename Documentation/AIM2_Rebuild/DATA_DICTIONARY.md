# Từ điển database v2

| Miền | Nguồn và khóa |
| --- | --- |
| Registry | Assets/AssetKey, aliases, binding, coverage, counter và GeometryMeasurements theo checkpoint v1. |
| Phạm vi | Projects/Id → Sections/Id → WorkScopes/Id. ScopeAssets nối từng hồ sơ về đoạn và hệ. |
| Mẫu | AssetTypes/AssetTypeKey → TypeEvidence, TypeProperties, AssetTypeAssignments. |
| Thuộc tính | PropertyDefinitions/PropertyKey cho kiểu và đơn vị. ClassPropertyRules cho loại áp dụng. PropertyValues lưu giá trị thưa, AssetPropertyEvidence truy nguyên kiểm tra. |
| Bàn giao | DesignPackages → WorkPackages → QualityChecks → AcceptanceRecords → HandoverPackages → OperationalRecords. InstallationRecords liên kết lô theo mẫu. |
| Vận hành | InspectionPlans → Inspections → Measurements và Defects. Defects → MaintenancePlans → WorkOrders → MaintenanceResults. |
| Kinh phí | Budgets theo WorkScopes. Một CostRecords theo WorkOrder để tránh cộng trùng theo tài sản. |
| Nâng cấp | UpgradeProjects → ReplacementRecords → ReplacementStock. OperationalAssets đọc trạng thái retired nghiệp vụ. |
| CDE | Documents → InformationContainers → ContainerRevisions → Approvals. AuditLogs giữ nhật ký thao tác. |
| Nguồn | SimulationScenarios, GenerationRules, PropertySources và tham chiếu kỹ thuật. |
| Trao đổi | ExportSnapshots, ImportJobs và ImportChanges là schema dự phòng cho bước Excel sau. |

Xem ràng buộc chính xác tại `Tools/BIM/aim2_schema.sql` và `Tools/BIM/aim2_business_v2.sql`.
