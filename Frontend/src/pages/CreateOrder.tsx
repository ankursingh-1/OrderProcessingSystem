import { useState, type ChangeEvent, type FormEvent } from "react";
import api from "../services/api";

function CreateOrder() {
  const [form, setForm] = useState({
    customerName: "",
    customerEmail: "",
    shippingAddress: "",
    productName: "Laptop",
    quantity: 1,
    unitPrice: 50000,
  });

  const [message, setMessage] = useState("");
  const [messageType, setMessageType] = useState<"success" | "danger">("success");
  const [loading, setLoading] = useState(false);

  const handleChange = (
    e: ChangeEvent<HTMLInputElement | HTMLTextAreaElement>
  ) => {
    const { name, value } = e.target;

    setForm((prev) => ({
      ...prev,
      [name]:
        name === "quantity" || name === "unitPrice"
          ? Number(value)
          : value,
    }));
  };

  const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();

    setLoading(true);
    setMessage("");

    try {
      const response = await api.post("/Orders", {
        customerName: form.customerName,
        customerEmail: form.customerEmail,
        shippingAddress: form.shippingAddress,
        items: [
          {
            productId: "11111111-1111-1111-1111-111111111111",
            productName: form.productName,
            quantity: form.quantity,
            unitPrice: form.unitPrice,
          },
        ],
      });

      setMessage(
        `Order created successfully! Order ID: ${response.data.id}`
      );
      setMessageType("success");

      setForm({
        customerName: "",
        customerEmail: "",
        shippingAddress: "",
        productName: "Laptop",
        quantity: 1,
        unitPrice: 50000,
      });
    } catch (error: unknown) {
      console.error("Order API Error:", error);

      const err = error as {
        response?: {
          status?: number;
          data?: unknown;
        };
        message?: string;
      };

      const errorData = err.response?.data;

      const errorMessage =
        typeof errorData === "string"
          ? errorData
          : errorData
            ? JSON.stringify(errorData)
            : err.message || "Unable to connect to OrderService.";

      setMessage(
        `Order creation failed (${err.response?.status ?? "Network"}): ${errorMessage}`
      );
      setMessageType("danger");
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="container">
      <div className="row justify-content-center">
        <div className="col-lg-8 col-md-10">

          <div className="card shadow-sm">
            <div className="card-header bg-primary text-white">
              <h5 className="mb-0">Create New Order</h5>
            </div>

            <div className="card-body p-4">

              {message && (
                <div className={`alert alert-${messageType}`}>
                  {message}
                </div>
              )}

              <form onSubmit={handleSubmit}>

                <h6 className="mb-3">Customer Information</h6>

                <div className="row mb-3 align-items-center">
  <label className="col-md-3 col-form-label">
    Customer Name
  </label>

  <div className="col-md-9">
    <input
      type="text"
      className="form-control"
      name="customerName"
      value={form.customerName}
      onChange={handleChange}
      placeholder="Enter customer name"
      required
    />
  </div>
</div>

                <div className="mb-3">
                  <label className="form-label">Customer Email</label>
                  <input
                    type="email"
                    className="form-control"
                    name="customerEmail"
                    value={form.customerEmail}
                    onChange={handleChange}
                    placeholder="Enter email address"
                    required
                  />
                </div>

                <div className="mb-4">
                  <label className="form-label">Shipping Address</label>
                  <textarea
                    className="form-control"
                    name="shippingAddress"
                    value={form.shippingAddress}
                    onChange={handleChange}
                    placeholder="Enter shipping address"
                    rows={2}
                    required
                  />
                </div>

                <hr />

                <h6 className="mb-3">Product Information</h6>

                <div className="mb-3">
                  <label className="form-label">Product Name</label>
                  <input
                    type="text"
                    className="form-control"
                    name="productName"
                    value={form.productName}
                    onChange={handleChange}
                    required
                  />
                </div>

                <div className="row">
                  <div className="col-md-6 mb-3">
                    <label className="form-label">Quantity</label>
                    <input
                      type="number"
                      className="form-control"
                      name="quantity"
                      min="1"
                      value={form.quantity}
                      onChange={handleChange}
                      required
                    />
                  </div>

                  <div className="col-md-6 mb-3">
                    <label className="form-label">Unit Price (₹)</label>
                    <input
                      type="number"
                      className="form-control"
                      name="unitPrice"
                      min="0"
                      value={form.unitPrice}
                      onChange={handleChange}
                      required
                    />
                  </div>
                </div>

                <div className="alert alert-light border">
                  <strong>Total Amount: </strong>
                  ₹{(form.quantity * form.unitPrice).toLocaleString("en-IN")}
                </div>

                <button
                  type="submit"
                  className="btn btn-primary"
                  disabled={loading}
                >
                  {loading ? "Creating Order..." : "Create Order"}
                </button>

              </form>
            </div>
          </div>

        </div>
      </div>
    </div>
  );
}

export default CreateOrder;