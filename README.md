# Event-Driven Order Processing & Fulfilment System

A full-stack Order Processing and Fulfilment System built using **ASP.NET Core Web API, .NET 8 Microservices, React, TypeScript, and SQL Server**.

The application manages the complete order lifecycle, including order creation, inventory reservation, payment processing, shipment creation, notification management, and event tracking.

## Project Overview

The system follows a microservices-based architecture where individual services handle specific business responsibilities.

Services communicate through an event-driven workflow using a SQL Server-backed EventBus with HTTP-based event dispatching.

## Technology Stack

### Backend
- C#
- ASP.NET Core Web API
- .NET 8
- Entity Framework Core
- SQL Server
- REST APIs
- Background Services

### Frontend
- React.js
- TypeScript
- Vite
- Bootstrap 5
- Bootstrap Icons
- Axios
- React Router DOM

### Development Tools
- Visual Studio 2022
- Visual Studio Code
- SQL Server Management Studio
- Git
- GitHub
- Swagger

## Project Architecture

```text
OrderProcessingSystem
│
├── Backend
│   ├── EventContracts
│   ├── EventBus
│   ├── OrderService
│   ├── InventoryService
│   ├── PaymentService
│   ├── ShippingService
│   └── NotificationService
│
└── Frontend
    ├── public
    ├── src
    │   ├── pages
    │   ├── services
    │   ├── App.tsx
    │   └── main.tsx
    ├── package.json
    └── vite.config.ts
```

## Microservices Description

| Service | Responsibility |
|---|---|
| OrderService | Create and manage customer orders |
| InventoryService | Manage products and inventory reservation |
| PaymentService | Process payment requests and payment status |
| ShippingService | Create, dispatch and deliver shipments |
| NotificationService | Store shipment notification records |
| EventBus | Manage event publishing, dispatching and retries |
| EventContracts | Maintain shared event contracts and DTOs |

## Application Modules

### 1. Dashboard
- Total Orders
- Pending Orders
- Completed Orders
- Failed Orders
- Total Order Value

### 2. Order Management
- Create new orders
- View all orders
- Track order status
- View customer and order information

### 3. Inventory Management
- View available products
- Track available stock
- Track reserved stock

### 4. Payment Management
- View payment records
- Track payment status
- View transaction references

### 5. Shipment Management
- View shipment records
- Track shipment numbers
- Dispatch shipments
- Mark shipments as delivered

### 6. Event Logs
- View published events
- Monitor processing status
- Track retry attempts
- View failed event details

## Order Processing Workflow

```text
        Customer Creates Order
                 |
                 v
            OrderService
                 |
                 v
             OrderCreated
                 |
                 v
          InventoryService
                 |
                 v
          InventoryReserved
                 |
                 v
           PaymentService
                 |
          +------+------+
          |             |
       Success        Failure
          |             |
          v             v
   PaymentAuthorized  PaymentFailed
          |             |
          v             v
   Inventory Confirm  Release Stock
          |
          v
   InventoryConfirmed
          |
          v
     ShippingService
          |
          v
     ShipmentCreated
          |
          v
   NotificationService
          |
          v
   Notification Record
```

## EventBus Implementation

The EventBus uses a SQL Server-backed event queue.

Key responsibilities:

- Publish events.
- Dispatch events to registered services through HTTP APIs.
- Track event processing status.
- Retry failed event deliveries.
- Maintain failed events in DeadLetter state.

**Note:** RabbitMQ and Apache Kafka are not used in this implementation. Event delivery is handled through SQL Server and HTTP-based communication.

## Database

The application uses Microsoft SQL Server.

Databases:

- OrderProcessingDb
- InventoryServiceDb
- PaymentServiceDb
- ShippingServiceDb
- NotificationServiceDb
- EventBusDb

Entity Framework Core is used for database operations.

### Database Documentation

Database schema SQL files and ER diagrams are available in the `Database` directory.

- `Database/Schemas/` – Contains SQL schema scripts for all six databases.
- `Database/ER-Diagrams/` – Contains the complete ER diagram PDF, individual database ER diagrams, and database architecture diagram.

## Local Development Setup

### Prerequisites

- .NET 8 SDK
- Node.js and npm
- SQL Server
- Visual Studio 2022
- Visual Studio Code

### Backend Setup

1. Open the solution in Visual Studio 2022.
2. Configure SQL Server connection strings in the respective service configuration files.
3. Verify service URLs in `appsettings.json`.
4. Build the solution.
5. Start the backend services.

### Backend Service URLs

| Service | Local URL |
|---|---|
| OrderService | https://localhost:7159 |
| InventoryService | https://localhost:7060 |
| PaymentService | https://localhost:7128 |
| ShippingService | https://localhost:7232 |
| NotificationService | https://localhost:7056 |
| EventBus | https://localhost:7221 |

Swagger is available at:

```text
https://localhost:7159/swagger
https://localhost:7060/swagger
https://localhost:7128/swagger
https://localhost:7232/swagger
https://localhost:7056/swagger
https://localhost:7221/swagger
```

### Frontend Setup

Navigate to the Frontend directory:

```bash
cd Frontend
```

Install dependencies:

```bash
npm install
```

Start the development server:

```bash
npm run dev
```

Open the application:

```text
http://localhost:5173
```

Create a production build:

```bash
npm run build
```

## API Integration

The React frontend communicates with backend microservices through REST APIs using Axios.

The main API operations include:

- Order creation and retrieval.
- Product and inventory retrieval.
- Payment record retrieval.
- Shipment retrieval and status updates.
- Event log retrieval.
- Notification retrieval.

Individual API endpoints can be explored through the Swagger documentation of each service.

## Current Implementation Notes

- NotificationService currently stores notification records in SQL Server; actual SMTP or third-party email delivery is not implemented.
- EventBus uses SQL Server-backed event processing and HTTP dispatch.
- Each microservice maintains its own database.
- Local HTTPS service URLs are configured for development.

## Build Verification

Backend:
- 7 projects successfully rebuilt.
- 0 build failures.

Frontend:
- TypeScript compilation successful.
- Vite production build successful.
- 85 modules transformed.

## Future Improvements

- Integrate SMTP or SendGrid for actual email delivery.
- Add authentication and role-based authorization.
- Improve monitoring and centralized logging.
- Add automated unit and integration tests.
- Add Docker-based deployment support.
- Improve retry and DeadLetter management.


GitHub: https://github.com/ankursingh-1

