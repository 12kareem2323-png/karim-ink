"use strict";

const board = document.querySelector("#board");
const ink = board.getContext("2d");
const palette = [...document.querySelectorAll("[data-ink]")];
const undo = document.querySelector("#undo");
const clear = document.querySelector("#clear");
const save = document.querySelector("#save");
const status = document.querySelector("#status");
const strokes = [];
let colour = palette[0].dataset.ink;
let active = null;

function position(event) {
  const bounds = board.getBoundingClientRect();
  return {
    x: (event.clientX - bounds.left) * board.width / bounds.width,
    y: (event.clientY - bounds.top) * board.height / bounds.height,
  };
}

function paint(stroke, from, to = from) {
  ink.beginPath();
  ink.fillStyle = stroke.colour;
  ink.strokeStyle = stroke.colour;
  ink.lineWidth = 6;
  ink.lineCap = "round";
  if (from === to) {
    ink.arc(from.x, from.y, 3, 0, Math.PI * 2);
    ink.fill();
    return;
  }
  ink.moveTo(from.x, from.y);
  ink.lineTo(to.x, to.y);
  ink.stroke();
}

function redraw() {
  ink.fillStyle = "#f7f1e8";
  ink.fillRect(0, 0, board.width, board.height);
  ink.fillStyle = "#d9cfc3";
  for (let y = 24; y < board.height; y += 28) {
    for (let x = 24; x < board.width; x += 28) ink.fillRect(x, y, 2, 2);
  }
  for (const stroke of strokes) {
    paint(stroke, stroke.points[0]);
    for (let i = 1; i < stroke.points.length; i++) {
      paint(stroke, stroke.points[i - 1], stroke.points[i]);
    }
  }
}

function updateTools() {
  undo.disabled = clear.disabled = save.disabled = strokes.length === 0 || active !== null;
}

function begin(event) {
  if (active !== null || event.button !== 0) return;
  board.setPointerCapture(event.pointerId);
  const point = position(event);
  active = { pointer: event.pointerId, colour, points: [point] };
  paint(active, point);
  updateTools();
}

function move(event) {
  if (active?.pointer !== event.pointerId) return;
  const point = position(event);
  paint(active, active.points.at(-1), point);
  active.points.push(point);
}

function end(event) {
  if (active?.pointer !== event.pointerId) return;
  strokes.push(active);
  active = null;
  updateTools();
}

if (ink) {
  document.querySelector("#tools").hidden = false;
  redraw();
  board.addEventListener("pointerdown", begin);
  board.addEventListener("pointermove", move);
  board.addEventListener("pointerup", end);
  board.addEventListener("pointercancel", end);
  board.addEventListener("lostpointercapture", end);

  for (const button of palette) {
    button.addEventListener("click", () => {
      colour = button.dataset.ink;
      for (const swatch of palette) swatch.setAttribute("aria-pressed", String(button === swatch));
    });
  }

  undo.addEventListener("click", () => {
    strokes.pop();
    redraw();
    updateTools();
    status.textContent = "Last stroke removed.";
  });
  clear.addEventListener("click", () => {
    if (!window.confirm("Clear this sketch?")) return;
    strokes.length = 0;
    redraw();
    updateTools();
    status.textContent = "Sketch cleared.";
  });
  save.addEventListener("click", () => {
    board.toBlob(blob => {
      if (!blob) {
        status.textContent = "The sketch could not be saved.";
        return;
      }
      const url = URL.createObjectURL(blob);
      const link = document.createElement("a");
      link.href = url;
      link.download = "velin-sketch.png";
      link.click();
      window.setTimeout(() => URL.revokeObjectURL(url), 1000);
      status.textContent = "PNG download started.";
    }, "image/png");
  });
} else {
  status.classList.remove("sr-only");
  status.textContent = "The drawing pad is unavailable in this browser.";
}
