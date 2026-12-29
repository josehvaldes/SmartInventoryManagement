# Smart Inventory Management System - Domain Model

## Overview

This document describes the current types in `src/Inventory/SmartInventory.Domain`. The project targets .NET 10 and references MediatR for domain-event notifications. Persistence constraints, application-layer validation, and planned workflows are separate from the behavior implemented by these types.

The model contains inventory entities, tenant and identity types, enumerations, events, and exceptions. Some types encapsulate behavior; others expose mutable properties. A property or enum value does not by itself enforce a business rule or state transition.

## Shared Model

- `ITenantEntity` exposes a mutable `Guid TenantId`. All eight inventory entities below implement it.
- `BaseEntity` maintains an `IReadOnlyCollection<IDomainEvent>` and exposes `ClearDomainEvents()`. `Stock`, `Tenant`, `TenantMembership`, and `TenantRequest` derive from it.
- `SystemTenants` defines `LegacyTenantId`, `LegacyTenantMembershipId`, and `LegacyUserId` as fixed GUIDs for the legacy tenant, membership, and user.
- `Address` is a mutable class with `Street`, `City`, `State`, `PostalCode`, and `Country` strings. `GetFullAddress()` formats the address, omitting blank state and postal code; `Equals(Address)` compares the five fields. It is not immutable.

## Inventory Entities

All entities in this section have a `Guid TenantId`. Except for `Product`, most properties are publicly settable; `StockTransaction` uses init-only properties except for `TenantId`. This section lists the model fields, not database constraints or guaranteed relationships.

### Product

- Identity and description: `Id`, `SKU`, `Name`, `Description`, `Category` (`ProductCategory`), `UnitOfMeasure`, and `ImageUrl`.
- Stock and price settings: `MinimumStockLevel`, `ReorderPoint`, `ReorderQuantity`, and nullable `UnitCost`.
- Status and audit: `IsActive`, `CreatedAt`, `UpdatedAt`, `CreatedBy`, and `UpdatedBy`.
- `Create(...)` generates an ID, sets the supplied fields, activates the product, and initializes creation and update audit fields. It does not assign `TenantId`.
- `UpdateDetails(...)` updates product details, active status, and update audit fields. `UpdateImageUrl(...)` changes the image URL and update audit fields.
- `ValidateStockLevel(currentStock)` returns whether the supplied quantity is greater than or equal to `MinimumStockLevel`. These methods do not themselves validate all product inputs.

### Warehouse

- Properties: `Id`, `Code`, `Name`, nullable `Address`, `WarehouseType`, nullable `Capacity`, `ManagerName`, `ManagerEmail`, `ManagerPhone`, `IsActive`, `CreatedAt`, and `UpdatedAt`.
- `Create(...)` generates an ID, sets the supplied details, activates the warehouse, and initializes timestamps. `Update(...)` changes details, status, and `UpdatedAt`.
- The factory does not assign `TenantId`. Although both methods accept a user argument, `Warehouse` does not store it in an audit property.

### Stock

- Properties: `Id`, `ProductId`, `WarehouseId`, `QuantityOnHand`, `QuantityReserved`, `QuantityAvailable`, nullable `LastStockTakeDate`, `LastUpdatedAt`, and non-nullable `LastTransactionId`.
- `RemoveStock(quantity, transactionId)` throws `InsufficientStockException` if `QuantityAvailable` is less than the requested quantity. Otherwise it subtracts from on-hand and available quantities, updates both timestamps and `LastTransactionId`, and records a `StockLevelChangedEvent` using the previous and new available quantities.
- The method does not check that the requested quantity is positive or create a `StockTransaction`; those concerns must not be inferred from this type. `QuantityAvailable` is a settable property in the domain model, regardless of persistence configuration.

### StockTransaction

- Properties: `Id`, `TransactionNumber`, `ProductId`, `WarehouseId`, `TransactionType`, `Quantity`, nullable `UnitCost`, `TotalCost`, `ReferenceNumber`, nullable `SourceWarehouseId` and `DestinationWarehouseId`, `Reason`, `Notes`, `TransactionDate`, `CreatedAt`, `CreatedBy`, `IsReversed`, and nullable `ReversedByTransactionId`.
- These fields are init-only except for `TenantId`; the class does not implement calculation, reversal, or stock-update methods.

### Supplier

- Properties: `Id`, `Code`, `Name`, `ContactPerson`, `Email`, `Phone`, nullable `Address`, `PaymentTerms`, `LeadTimeDays`, nullable `MinimumOrderValue`, `Rating`, `IsActive`, `CreatedAt`, and `UpdatedAt`.
- Defaults include `LeadTimeDays = 0`, `Rating = 3.0`, and `IsActive = true`.
- `CanFulfillOrder(orderValue)` returns true when no minimum is set or when the value meets the minimum.

### PurchaseOrder

- Properties: `Id`, `OrderNumber`, `SupplierId`, `WarehouseId`, `OrderDate`, `ExpectedDeliveryDate`, nullable `ActualDeliveryDate`, `Status`, `SubTotal`, `TaxAmount`, `ShippingCost`, `TotalAmount`, `Notes`, `ApprovedBy`, nullable `ApprovedAt`, `CreatedAt`, `CreatedBy`, `UpdatedAt`, and `UpdatedBy`.
- `Items` is an initially empty `List<PurchaseOrderItem>`. The class does not implement status-transition, total-calculation, or receipt methods.

### PurchaseOrderItem

- Properties: `Id`, `PurchaseOrderId`, `ProductId`, `Quantity`, `UnitCost`, `TotalCost`, `ReceivedQuantity`, and `Notes`.
- `ReceivedQuantity` defaults to zero. Totals and receipt behavior are not computed by this class.

### StockAlert

- Properties: `Id`, `ProductId`, `WarehouseId`, `AlertType`, `CurrentQuantity`, `ThresholdQuantity`, `Message`, `Severity`, `Status`, `CreatedAt`, nullable `AcknowledgedAt`, `AcknowledgedBy`, nullable `ResolvedAt`, `ResolvedBy`, and `ResolutionNotes`.
- The class exposes data but does not implement acknowledgment, resolution, or automatic-resolution methods.

## Tenant and Identity Types

These types live in the `Identity` namespace. Their presence does not imply that provisioning workflows, validation, or invitation delivery are complete.

### Tenant

- `Id`, `Name`, `Slug`, `Status` (`TenantStatus`), `CreatedAt`, and nullable `UpdatedAt` have private setters.
- Inherits `BaseEntity`. `Create(name, slug)` starts in `Provisioning`; `UpdateStatus` enforces a table of allowed transitions and throws `InvalidTenantStatusTransitionException` for the others.

### TenantMembership

- `Id`, `TenantId`, `UserId`, `Role` (`TenantRole`), `JoinedAt`, `IsActive`, and the `Tenant` navigation property have private setters.
- Inherits `BaseEntity`. `Create(tenantId, userId, role)` creates an active membership; there is no role-change method.
- `TenantRole` is the only role model of the Inventory API (ADR 0002).

### TenantRequest

- Properties: `Id`, `OwnerName`, `OwnerEmail`, `TenantName`, `Slug`, `PhoneNumber`, `Status`, `ErrorMessage`, `CreatedAt`, `CompletedAt`, `TenantId` (the tenant created from the request), the decision audit (`DecidedById`, `DecidedBy`, `DecidedAt`, `DecisionReason`), and the `Invitation` navigation property.
- `Status` defaults to `Requested`. `Create(name, slug, ownerName, ownerEmail, phoneNumber)` generates an ID and initializes the request; it raises no domain event. The transition to `Invited` adds a `TenantRequestInvitedEvent` containing a copy of the request.
- The properties have private setters. `UpdateStatus` enforces a table of allowed transitions and throws `InvalidStatusTransitionException` for the others; `AcceptInvitation` applies the invitation rules, including expiration.
- `Complete(tenantId)` is the only way to reach `Completed`, because it also records `TenantId` and `CompletedAt`.

### TenantInvitation

- `Id`, `TenantRequestId`, `InvitationCodeHash` (the code itself is never stored), `ExpiresAt`, `AcceptedAt`, `RevokedAt`, and `CreatedAt` have private setters. A request has at most one invitation.

### ProvisioningOperation

- Properties: `Id`, `TenantRequestId`, `Status` (`ProvisioningOperationStatus`), `ErrorMessage`, and `FormContent`.
- Status defaults to `Pending`; the class itself does not enforce transitions or retry behavior.

### User and RefreshToken

- `User`: `Id` (generated by default), `Email`, `PasswordHash`, `Name`, `Username`, and `IsActive`. `CreateActive(name, username, email, passwordHash)` creates an active user. A user is linked to tenants only through `TenantMembership`.
- `RefreshToken`: `Id`, `TokenHash` (SHA-256 of the raw token, which is never stored), `UserId`, `User`, `TenantId` (the tenant of the login), `FamilyId` (shared by every token that rotates from the same login), `ExpiresAt`, `CreatedAt` (UTC at creation), `IsRevoked`, and nullable `ReplacedByTokenHash`. `Issue` starts a family, `Rotate` revokes the token and returns its replacement, and `Revoke` can be repeated.

## Enumerations

Values below are the numeric values declared in the domain project; their declaration alone does not implement a workflow.

| Enum | Members and values |
| --- | --- |
| `ProductCategory` | `Electronics = 1`, `Consumables = 2`, `Equipment = 3`, `Tools = 4`, `Safety = 5`, `RawMaterials = 6`, `FinishedGoods = 7`, `Packaging = 8`, `Other = 99` |
| `UnitOfMeasure` | `Piece = 1`, `Box = 2`, `Pallet = 3`, `Kilogram = 10`, `Gram = 11`, `Pound = 12`, `Liter = 20`, `Milliliter = 21`, `Gallon = 22`, `Meter = 30`, `Centimeter = 31`, `Foot = 32`, `SquareMeter = 40`, `CubicMeter = 50` |
| `WarehouseType` | `Main = 1`, `Regional = 2`, `Transit = 3`, `ReturnCenter = 4`, `Virtual = 5` |
| `TransactionType` | `Receipt = 1`, `Issue = 2`, `Adjustment = 3`, `Transfer = 4`, `Return = 5`, `Damage = 6`, `StockTake = 7` |
| `PurchaseOrderStatus` | `Draft = 1`, `Submitted = 2`, `Confirmed = 3`, `PartiallyReceived = 4`, `Received = 5`, `Cancelled = 6`, `Closed = 7` |
| `StockAlertType` | `LowStock = 1`, `BelowReorderPoint = 2`, `Overstock = 3`, `NoMovement = 4`, `NegativeStock = 5` |
| `AlertStatus` | `New = 1`, `Acknowledged = 2`, `InProgress = 3`, `Resolved = 4`, `Ignored = 5` |
| `AlertSeverity` | `Low = 1`, `Medium = 2`, `High = 3`, `Critical = 4` |
| `TenantStatus` | `Active = 1`, `Suspended = 2`, `Provisioning = 3` |
| `TenantRole` | `Admin = 1`, `Manager = 2`, `Member = 3` |
| `TenantRequestStatus` | `Requested = 0`, `Invited = 1`, `Provisioning = 2`, `Completed = 3`, `Rejected = 4`, `Expired = 5` |
| `ProvisioningOperationStatus` | `Pending = 1`, `Running = 2`, `Failed = 3`, `Completed = 4` |

## Domain Events

`IDomainEvent` extends MediatR's `INotification`. `BaseEntity` stores only events implementing this interface; publishing and handling are outside this project.

| Event | Fields | Implements `IDomainEvent` |
| --- | --- | --- |
| `StockLevelChangedEvent` | `ProductId`, `WarehouseId`, `OldQuantity`, `NewQuantity`, `ChangeReason`, `OccurredAt` | Yes |
| `StockTransactionCreatedEvent` | `TransactionId`, `TransactionType`, `ProductId`, `WarehouseId`, `Quantity`, `Price`, `CreatedAt` | Yes |
| `TenantRequestInvitedEvent` | `TenantRequest` | Yes |
| `ProductReorderPointReachedEvent` | `ProductId`, `WarehouseId`, `CurrentQuantity`, `TotalQuantity`, `ReorderPoint`, `ReorderQuantity`, `OccurredAt` | No |
| `PurchaseOrderReceivedEvent` | `PurchaseOrderId`, `OrderNumber`, `SupplierId`, `WarehouseId`, `TotalItems`, `TotalValue`, `ReceivedAt` | No |

`Stock.RemoveStock(...)` records `StockLevelChangedEvent`, and `TenantRequest.UpdateStatus(...)` records `TenantRequestInvitedEvent` on the `Requested` → `Invited` transition (handled in Provisioning by `TenantRequestInvitedEventHandler`). The project does not define the subscribers previously described in this document.

## Domain Exceptions

| Exception | Data |
| --- | --- |
| `InsufficientStockException` | `ProductId`, `WarehouseId`, `RequestedQuantity`, `AvailableQuantity` |
| `InvalidStockOperationException` | `Reason` |
| `ProductNotFoundException` | `ProductId` |
| `DuplicateEntityException` | `EntityId` |

Each exception derives from `Exception` and constructs its message from its fields. `Stock.RemoveStock(...)` uses `InsufficientStockException`.

## Relationships and Boundaries

- Inventory entities carry `TenantId`; tenant scoping and cross-tenant enforcement depend on application and persistence code, not on the interface alone.
- `Stock`, `StockTransaction`, and `StockAlert` reference products and warehouses by ID. `PurchaseOrder` references a supplier and warehouse by ID and holds its item list; each item references its order and product by ID.
- `TenantMembership` identifies a user and tenant and has a `Tenant` navigation property. `TenantRequest` and `ProvisioningOperation` are linked by `TenantRequestId`, and `RefreshToken` links to a user and a tenant.
- No `Money`, `SupplierProduct`, stock-transfer, stock-valuation, or low-stock service type is defined in this project. Database uniqueness, computed columns, constraints, aggregate boundaries, and workflow transitions must be verified in the owning layers before being treated as guarantees.

## Related Documents

- [Architecture overview](smart-inventory-architecture.md)
- [Tenant provisioning ADR](../adr/0006-tenant-provisioning.md)

**Last reviewed:** December 2026