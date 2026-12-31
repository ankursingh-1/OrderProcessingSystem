import { useEffect, useState } from "react";
import api from "../services/api";

interface Order {
  id: string;
  customerName: string;
  customerEmail: string;
  totalAmount: number;
  status: string | number;
  createdAt: string;
}

function Orders() {
  const [orders, setOrders] = useState<Order[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const fetchOrders = async () => {
    try {
      setLoading(true);
      setError("");

      const response = await api.get("/Orders");
      setOrders(response.data);
    } catch (err) {
      console.error("Orders API Error:", err);
      setError("Unable to load orders. Check OrderService.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchOrders();
  }, []);

  const getStatus = (status: string | number): string => {
    if (typeof status === "number") {
      const statusMap: Record<number, string> = {
        0: "Pending",
        3: "Confirmed",
      };

      return statusMap[status] ?? `Unknown (${status})`;
    }

    return status;
  };

  const getStatusBadge = (status: string | number) => {
    const statusText = getStatus(status);

    let badgeClass = "bg-secondary";

    switch (statusText.toLowerCase()) {
      case "pending":
        badgeClass = "bg-warning text-dark";
        break;

      case "confirmed":
        badgeClass = "bg-success";
        break;

      case "cancelled":
      case "failed":
        badgeClass = "bg-danger";
        break;

      case "inventoryreserved":
      case "paymentprocessing":
        badgeClass = "bg-info text-dark";
        break;
    }

    return (
      <span className={`badge ${badgeClass}`}>
        {statusText}
      </span>
    );
  };

  return (
    <div className="card">
      <div className="card-header d-flex justify-content-between align-items-center">
        <h5 className="mb-0">All Orders</h5>

        <button
          className="btn btn-sm btn-primary"
          onClick={fetchOrders}
          disabled={loading}
        >
          Refresh
        </button>
      </div>

      <div className="card-body">
        {loading && <p>Loading orders...</p>}

        {error && <div className="alert alert-danger">{error}</div>}

        {!loading && !error && orders.length === 0 && (
          <p className="text-muted">No orders found.</p>
        )}

        {!loading && !error && orders.length > 0 && (
          <div className="table-responsive">
            <table className="table table-bordered table-striped text-center align-middle">
              <thead>
                <tr>
                  <th>Order ID</th>
                  <th>Customer</th>
                  <th>Email</th>
                  <th>Amount</th>
                  <th>Status</th>
                  <th>Date</th>
                </tr>
              </thead>

              <tbody>
                {orders.map((order) => (
                  <tr key={order.id}>
                    <td>{order.id}</td>
                    <td>{order.customerName}</td>
                    <td>{order.customerEmail}</td>
                    <td>
                      ₹{(order.totalAmount ?? 0).toLocaleString("en-IN")}
                    </td>
                    <td>{getStatusBadge(order.status)}</td>
                    <td>
                      {new Date(order.createdAt).toLocaleDateString("en-IN")}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}

export default Orders;