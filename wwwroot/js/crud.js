const page = document.querySelector("[data-crud-page]");
const rows = page.querySelector("[data-crud-rows]");
const columns = [...page.querySelectorAll("thead [data-field]")];
const addButton = page.querySelector('[data-crud-action="create"]');
const editor = document.getElementById("crud-editor");
const editorModal = bootstrap.Modal.getOrCreateInstance(editor);
const form = editor.querySelector("form");
const saveButton = form.querySelector('[type="submit"]');
const formErrors = form.querySelector("[data-crud-errors]");
const fields = [...form.querySelectorAll("input[name]:not([type=hidden]), select[name]")];
const lookups = form.querySelectorAll("[data-lookup]");
const details = document.getElementById("crud-details");
const detailsModal = bootstrap.Modal.getOrCreateInstance(details);
const confirmation = document.getElementById("crud-delete");
const deleteModal = bootstrap.Modal.getOrCreateInstance(confirmation);
const confirmButton = confirmation.querySelector("[data-crud-confirm-delete]");
const notifications = page.querySelector("[data-crud-notifications]");
const token = form.elements.namedItem("__RequestVerificationToken").value;
const totalFormat = new Intl.NumberFormat("vi-VN", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

let editingId = null;
let deletingId;
let opening = false;
let writing = false;
let listRequest = 0;

async function request(path, { id, method = "GET", body } = {}) {
    const url = new URL(path, location.href);
    if (id !== undefined) {
        url.searchParams.set("id", id);
    }

    const headers = { Accept: "application/json" };
    if (method !== "GET") {
        headers.RequestVerificationToken = token;
    }
    if (body !== undefined) {
        headers["Content-Type"] = "application/json";
    }

    let response;
    try {
        response = await fetch(url, { method, headers, body: JSON.stringify(body) });
    } catch {
        throw new Error("Không thể kết nối với máy chủ. Vui lòng thử lại.");
    }
    const result = await response.json().catch(() => null);
    if (!response.ok || !result?.success) {
        const error = new Error(result?.message ?? "Không thể xử lý yêu cầu. Vui lòng thử lại.");
        error.fields = result?.errors;
        throw error;
    }
    return result;
}

function notify(message, success) {
    const element = document.createElement("div");
    element.className = `toast align-items-center border-0 pe-none ${success ? "text-bg-success" : "text-bg-danger"}`;
    const content = document.createElement("div");
    content.className = "toast-body";
    content.textContent = message;
    element.append(content);
    notifications.append(element);

    const toast = new bootstrap.Toast(element, { delay: 3000 });
    element.addEventListener("hidden.bs.toast", () => {
        toast.dispose();
        element.remove();
    }, { once: true });
    toast.show();
}

function setValue(element, value) {
    switch (element.dataset.format) {
        case "pass": {
            const badge = document.createElement("span");
            badge.className = `badge rounded-pill ${value ? "text-bg-success" : "text-bg-danger"}`;
            badge.textContent = value ? "Đạt" : "Chưa đạt";
            element.replaceChildren(badge);
            break;
        }
        case "score":
            element.textContent = String(value).replace(".", ",");
            break;
        case "total":
            element.textContent = totalFormat.format(value);
            break;
        case "date":
            element.textContent = value.split("-").reverse().join("/");
            break;
        default:
            element.textContent = value ?? "—";
    }
}

function showListStatus(message, retry = false) {
    const row = document.createElement("tr");
    const cell = row.insertCell();
    cell.colSpan = columns.length + 1;
    cell.className = "text-body-secondary";
    cell.textContent = message;
    if (retry) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn btn-outline-primary btn-sm ms-2";
        button.dataset.crudAction = "retry";
        button.textContent = "Tải lại danh sách";
        cell.append(button);
    }
    rows.replaceChildren(row);
}

function renderRows(items) {
    if (items.length === 0) {
        showListStatus("Chưa có bản ghi.");
        return;
    }

    const fragment = document.createDocumentFragment();
    for (const item of items) {
        const row = document.createElement("tr");
        for (const column of columns) {
            const cell = row.insertCell();
            cell.dataset.format = column.dataset.format ?? "";
            setValue(cell, item[column.dataset.field]);
        }
        const actions = row.insertCell();
        actions.className = "text-nowrap";
        for (const [action, label, color] of [
            ["details", "Chi tiết", "secondary"],
            ["edit", "Sửa", "primary"],
            ["delete", "Xóa", "danger"]
        ]) {
            const button = document.createElement("button");
            button.type = "button";
            button.className = `btn btn-sm btn-outline-${color} me-1`;
            button.dataset.crudAction = action;
            button.dataset.id = item[page.dataset.key];
            button.textContent = label;
            button.setAttribute("aria-label", `${label} ${button.dataset.id}`);
            actions.append(button);
        }
        fragment.append(row);
    }
    rows.replaceChildren(fragment);
}

async function loadRows(savedMessage) {
    const requestNumber = ++listRequest;
    try {
        const result = await request(page.dataset.listUrl);
        if (requestNumber === listRequest) {
            renderRows(result.data);
        }
        if (savedMessage) {
            notify(savedMessage, true);
        }
    } catch (error) {
        if (requestNumber === listRequest) {
            showListStatus("Chưa tải được danh sách.", true);
            notify(savedMessage ? `${savedMessage} Chưa tải được danh sách mới.` : error.message, false);
        } else if (savedMessage) {
            notify(savedMessage, true);
        }
    }
}

function clearFormErrors() {
    formErrors.hidden = true;
    formErrors.replaceChildren();
    for (const field of fields) {
        field.classList.remove("is-invalid");
        field.removeAttribute("aria-invalid");
    }
}

function showFormErrors(errors) {
    const list = document.createElement("ul");
    list.className = "mb-0";
    let firstInvalid;
    for (const [name, messages] of Object.entries(errors)) {
        const field = form.elements.namedItem(name);
        if (field instanceof HTMLElement) {
            field.classList.add("is-invalid");
            field.setAttribute("aria-invalid", "true");
            firstInvalid ??= field;
        }
        for (const message of messages) {
            const item = document.createElement("li");
            item.textContent = field?.labels?.[0] ? `${field.labels[0].textContent} — ${message}` : message;
            list.append(item);
        }
    }
    formErrors.replaceChildren(list);
    formErrors.hidden = false;
    firstInvalid?.focus();
}

function openModal(element, modal, trigger, focusOnShow) {
    if (focusOnShow) {
        element.addEventListener("shown.bs.modal", () => focusOnShow.focus(), { once: true });
    }
    element.addEventListener("hidden.bs.modal", () => {
        (trigger.isConnected && !trigger.disabled ? trigger : addButton).focus();
    }, { once: true });
    modal.show(trigger);
}

async function openEditor(trigger, id) {
    form.reset();
    saveButton.disabled = false;
    form.classList.remove("was-validated");
    clearFormErrors();
    editingId = id ?? null;
    editor.querySelector(".modal-title").textContent = `${id === undefined ? "Thêm" : "Sửa"} ${page.dataset.itemName}`;

    const [options, detailsResult] = await Promise.all([
        page.dataset.optionsUrl ? request(page.dataset.optionsUrl) : null,
        id === undefined ? null : request(page.dataset.detailsUrl, { id })
    ]);
    for (const select of lookups) {
        select.replaceChildren(select.options[0], ...options.data[select.name].map(entry => new Option(entry.label, entry.value)));
    }
    for (const field of fields) {
        if (field.hasAttribute("data-create-key")) {
            field.readOnly = id !== undefined;
            field.disabled = id !== undefined;
        }
        if (detailsResult) {
            field.value = detailsResult.data[field.name] ?? "";
        }
    }

    const resultKey = form.querySelector("[data-result-key]");
    if (resultKey) {
        resultKey.hidden = id === undefined;
        resultKey.querySelector("input").value = id ?? "";
    }
    openModal(editor, editorModal, trigger, fields.find(field => !field.disabled));
}

page.addEventListener("click", async event => {
    const button = event.target.closest("button[data-crud-action]");
    if (!button || opening || writing) {
        return;
    }

    opening = true;
    button.disabled = true;
    const id = button.dataset.id;
    try {
        switch (button.dataset.crudAction) {
            case "create":
            case "edit":
                await openEditor(button, id);
                break;
            case "details": {
                const result = await request(page.dataset.detailsUrl, { id });
                for (const field of details.querySelectorAll("[data-field]")) {
                    setValue(field, result.data[field.dataset.field]);
                }
                openModal(details, detailsModal, button);
                break;
            }
            case "delete":
                deletingId = id;
                confirmButton.disabled = false;
                confirmation.querySelector("[data-crud-delete-key]").textContent = id;
                openModal(confirmation, deleteModal, button, confirmation.querySelector(".modal-footer [data-bs-dismiss]"));
                break;
            case "retry":
                await loadRows();
                break;
        }
    } catch (error) {
        notify(error.message, false);
    } finally {
        button.disabled = false;
        opening = false;
    }
});

form.addEventListener("submit", async event => {
    event.preventDefault();
    if (writing || saveButton.disabled) {
        return;
    }

    clearFormErrors();
    for (const field of fields) {
        if (field.type === "text") {
            field.value = field.value.trim();
        }
    }
    if (!form.checkValidity()) {
        form.classList.add("was-validated");
        form.querySelector(":invalid")?.focus();
        notify("Vui lòng kiểm tra dữ liệu đã nhập.", false);
        return;
    }

    const body = Object.fromEntries(fields.filter(field => !field.disabled).map(field => [
        field.name,
        field.type === "number" ? field.valueAsNumber : field.value
    ]));
    const creating = editingId === null;
    writing = true;
    saveButton.disabled = true;
    let saved;
    try {
        saved = await request(creating ? page.dataset.createUrl : page.dataset.editUrl, {
            method: creating ? "POST" : "PUT",
            id: creating ? undefined : editingId,
            body
        });
    } catch (error) {
        if (error.fields && Object.keys(error.fields).length > 0) {
            showFormErrors(error.fields);
        }
        notify(error.message, false);
    } finally {
        writing = false;
        saveButton.disabled = Boolean(saved);
    }
    if (saved) {
        editorModal.hide();
        await loadRows(saved.message);
    }
});

confirmButton.addEventListener("click", async () => {
    if (writing || confirmButton.disabled) {
        return;
    }

    writing = true;
    confirmButton.disabled = true;
    let deleted;
    try {
        deleted = await request(page.dataset.deleteUrl, { id: deletingId, method: "DELETE" });
    } catch (error) {
        notify(error.message, false);
    } finally {
        writing = false;
        confirmButton.disabled = Boolean(deleted);
    }
    if (deleted) {
        deleteModal.hide();
        await loadRows(deleted.message);
    }
});

for (const modal of [editor, confirmation]) {
    modal.addEventListener("hide.bs.modal", event => {
        if (writing) {
            event.preventDefault();
        }
    });
}

loadRows();
