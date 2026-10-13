export default function PlaceholderPage({ title, message }) {
    return (
        <main style={{ display: "block" }}>
            <div className="card">
                <h2>{title}</h2>
                <p className="sub">{message}</p>
            </div>
        </main>
    );
}
