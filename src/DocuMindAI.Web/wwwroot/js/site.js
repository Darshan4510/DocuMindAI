document.addEventListener("DOMContentLoaded", () => {
  const fileInput = document.getElementById("file-input");
  const dropZone = document.getElementById("drop-zone");
  const uploadButton = document.getElementById("upload-button");
  const chosenFile = document.getElementById("chosen-file");
  const selectFile = (file) => {
    if (!file) return;
    chosenFile.textContent = file.name;
    uploadButton.disabled = false;
  };
  if (fileInput) fileInput.addEventListener("change", () => selectFile(fileInput.files[0]));
  if (dropZone) {
    ["dragenter", "dragover"].forEach((eventName) => dropZone.addEventListener(eventName, (event) => { event.preventDefault(); dropZone.classList.add("dragover"); }));
    ["dragleave", "drop"].forEach((eventName) => dropZone.addEventListener(eventName, (event) => { event.preventDefault(); dropZone.classList.remove("dragover"); }));
    dropZone.addEventListener("drop", (event) => {
      const file = event.dataTransfer.files[0];
      if (!file) return;
      const transfer = new DataTransfer(); transfer.items.add(file); fileInput.files = transfer.files; selectFile(file);
    });
  }
  document.querySelectorAll("[data-example]").forEach((button) => button.addEventListener("click", () => { const input = document.getElementById("question"); if (input) { input.value = button.dataset.example; input.focus(); } }));
  document.querySelectorAll("[data-loading-form]").forEach((form) => form.addEventListener("submit", () => { const button = form.querySelector("button[type='submit']"); if (button) { button.disabled = true; button.querySelector(".button-label")?.classList.add("d-none"); button.querySelector(".button-loading")?.classList.remove("d-none"); } }));
});
