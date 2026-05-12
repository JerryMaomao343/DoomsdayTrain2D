const boardData = [
      { x: 0, y: 0, type: "danger", label: "危险" },
      { x: 1, y: 0, type: "city", label: "城市" },
      { x: 2, y: 0, type: "plain", label: "荒原" },
      { x: 3, y: 0, type: "plain", label: "荒原" },
      { x: 4, y: 0, type: "danger", label: "危险" },
      { x: 5, y: 0, type: "danger", label: "危险" },
      { x: 6, y: 0, type: "plain", label: "荒原" },
      { x: 6, y: 1, type: "farm", label: "农田" },
      { x: 6, y: 2, type: "city", label: "城市" },
      { x: 6, y: 3, type: "plain", label: "荒原" },
      { x: 6, y: 4, type: "danger", label: "危险" },
      { x: 5, y: 4, type: "danger", label: "危险" },
      { x: 4, y: 4, type: "city", label: "城市" },
      { x: 3, y: 4, type: "danger", label: "危险" },
      { x: 2, y: 4, type: "plain", label: "荒原" },
      { x: 1, y: 4, type: "farm", label: "农田" },
      { x: 0, y: 4, type: "danger", label: "危险" },
      { x: 0, y: 3, type: "danger", label: "危险" },
      { x: 0, y: 2, type: "danger", label: "危险" },
      { x: 0, y: 1, type: "farm", label: "农田" }
    ];

    const state = {
      gold: 10,
      resource: 20,
      score: 0,
      position: 0,
      multiplier: 1,
      effectiveMultiplier: 1,
      roundMultiplierIncreased: false,
      reelMax: 5,
      lastRoll: [1, 1, 1],
      busy: false,
      trainMoving: false,
      gameOver: false,
      tradedThisStop: false,
      round: 0,
      shopItems: [],
      boughtShopItemsThisCity: [],
      scoreCard: null,
      pendingScoreCards: [],
      collectedScoreCards: [],
      disasterCards: [],
      gospelCards: [],
      lastDisasterCard: null,
      lastGospelCard: null,
      tileCoatings: [],
      serviceUsed: false,
      serviceUses: 0,
      cityPassMisses: 0,
      lap: 0,
      dangerLossMultiplier: 1,
      farmBaseResource: 5,
      pendingFarm: null,
      upgrades: [null, null, null, null],
      draggingUpgrade: null
    };

    const itemPool = [
      { id: "gold_card", name: "会员金卡", icon: "VIP", image: "Debit Card.png", price: 20, kind: "passive", description: "持有时，城市补给次数 +1。" },
      { id: "fuel", name: "高效燃油", icon: "F", image: "Petrol.png", price: 20, kind: "passive", description: "持有时，倍率始终 ×1.5。" },
      { id: "exhaust", name: "高效排气", icon: "E", image: "Fog Machine.png", price: 20, kind: "passive", description: "持有时，倍率 +0.5。" },
      { id: "hotline", name: "后勤热线", icon: "H", image: "Call.png", price: 15, kind: "usable", description: "使用时，获得 10 {resource}。" },
      { id: "recycle", name: "动能回收", icon: "R", image: "Gear.png", price: 30, kind: "passive", description: "持有时，引擎功率数字上限 -1。" },
      { id: "filter", name: "过滤器", icon: "F", image: "Filter.png", price: 20, kind: "passive", description: "持有时，每经过荒原获得 1 粮食，吃倍率。可多个累加。" }
    ];

    const scoreCardPool = [
      { id: "heart_of_africa", name: "非洲之心", image: "Diamond.png", price: 20, score: 40 },
      { id: "lego_head", name: "乐低人仔", image: "Lego Head.png", price: 15, score: 20 },
      { id: "lyre", name: "竖琴", image: "Lyre.png", price: 15, score: 25 },
      { id: "motherboard", name: "主板", image: "Motherboard.png", price: 30, score: 50 },
      { id: "ring", name: "钻戒", image: "Ring.png", price: 30, score: 55 },
      { id: "statue", name: "小金人", image: "Statue.png", price: 40, score: 120 },
      { id: "treasure", name: "杰克的宝藏", image: "Treasure Chest.png", price: 40, score: 110 },
      { id: "video_card", name: "显卡", image: "Video Card.png", price: 50, score: 125 }
    ];

    const disasterCardPool = [
      { id: "zombie_siege", name: "丧尸围城", image: "Zombie.png", description: "所有丧尸镀层的资源损失倍率 +0.2。" },
      { id: "financial_crisis", name: "金融危机", image: "Cheap.png", description: "所有金币开销倍率 +0.5。" }
    ];

    const gospelCardPool = [
      { id: "rain_blessing", name: "天降甘霖", image: "Rain.png", description: "为随机两个地块添加收获镀层。" },
      { id: "deep_dig", name: "掘地三尺", image: "Spade.png", description: "为随机两个地块添加宝藏镀层。" }
    ];

    const els = {
      board: document.getElementById("board"),
      train: document.getElementById("train"),
      playArea: document.getElementById("playArea"),
      reels: [
        document.getElementById("reel0"),
        document.getElementById("reel1"),
        document.getElementById("reel2")
      ],
      reelBoxes: Array.from(document.querySelectorAll(".reel")),
      centerRig: document.querySelector(".center-rig"),
      upgradeSlots: Array.from(document.querySelectorAll(".upgrade-slot")),
      slotMachine: document.querySelector(".slot-machine"),
      multiplier: document.getElementById("multiplier"),
      gold: document.getElementById("gold"),
      resource: document.getElementById("resource"),
      score: document.getElementById("score"),
      eventGold: document.getElementById("eventGold"),
      eventResource: document.getElementById("eventResource"),
      goldStat: document.getElementById("goldStat"),
      resourceStat: document.getElementById("resourceStat"),
      scoreStat: document.getElementById("scoreStat"),
      scoreCardStack: document.getElementById("scoreCardStack"),
      disasterCardStack: document.getElementById("disasterCardStack"),
      gospelCardStack: document.getElementById("gospelCardStack"),
      leverCost: document.getElementById("leverCost"),
      eventResourceRow: document.getElementById("eventResourceRow"),
      eventGoldStat: document.getElementById("eventGoldStat"),
      eventResourceStat: document.getElementById("eventResourceStat"),
      spinLever: document.getElementById("spinLever"),
      leverStick: document.getElementById("leverStick"),
      resetBtn: document.getElementById("resetBtn"),
      eventCloseBtn: document.getElementById("eventCloseBtn"),
      landEventPanel: document.getElementById("landEventPanel"),
      serviceSection: document.getElementById("serviceSection"),
      shopSection: document.getElementById("shopSection"),
      scoreCardSection: document.getElementById("scoreCardSection"),
      itemPopover: document.getElementById("itemPopover"),
      lapNotice: document.getElementById("lapNotice"),
      logPanel: document.getElementById("logPanel"),
      logToggle: document.getElementById("logToggle"),
      log: document.getElementById("log"),
      confirmOverlay: document.getElementById("confirmOverlay"),
      confirmMessage: document.getElementById("confirmMessage"),
      confirmOk: document.getElementById("confirmOk"),
      confirmCancel: document.getElementById("confirmCancel"),
      gameOverOverlay: document.getElementById("gameOverOverlay"),
      gameOverReason: document.getElementById("gameOverReason"),
      retryBtn: document.getElementById("retryBtn")
    };

    const wait = (ms) => new Promise(resolve => setTimeout(resolve, ms));
    let engineIdleTimer = null;
    let multiplierHotTimer = null;
    let itemPopoverHideTimer = null;
    let suppressTileOpenUntil = 0;
    let resetLeverPosition = () => {};
    const randInt = (min, max) => Math.floor(Math.random() * (max - min + 1)) + min;
    const chance = (probability) => Math.random() < probability;
    const randomFrom = (items) => items[randInt(0, items.length - 1)];
    const randomExcluding = (items, lastId) => {
      const pool = items.filter(item => item.id !== lastId);
      return randomFrom(pool.length ? pool : items);
    };

    function makeInitialCoatings() {
      return boardData.map(tile => tile.type === "danger" ? [{ type: "zombie" }] : []);
    }

    function buildBoard() {
      state.tileCoatings = makeInitialCoatings();
      boardData.forEach((tile, index) => {
        const node = document.createElement("div");
        node.className = `tile ${tile.type}`;
        node.dataset.index = index;
        node.dataset.label = tile.label;
        node.style.setProperty("--x", tile.x);
        node.style.setProperty("--y", tile.y);

        const coatingHtml = `<div class="tile-coatings" aria-hidden="true"></div>`;
        if (tile.type === "city") {
          node.innerHTML = `${coatingHtml}<div class="tile-icon" aria-label="城市">C</div>`;
        } else if (tile.type === "farm") {
          node.innerHTML = `${coatingHtml}<div class="tile-icon" aria-label="农田"><span>田</span></div>`;
        } else {
          node.innerHTML = coatingHtml;
        }

        node.addEventListener("click", (event) => {
          openStoppedTilePanel(index, event);
        });

        els.board.insertBefore(node, els.train);
      });
      renderTileCoatings();
    }

    function tileNode(index) {
      return els.board.querySelector(`[data-index="${index}"]`);
    }

    function tileCenter(index) {
      const tile = tileNode(index);
      const tileRect = tile.getBoundingClientRect();
      const boardRect = els.board.getBoundingClientRect();
      return {
        x: tileRect.left - boardRect.left + tileRect.width / 2,
        y: tileRect.top - boardRect.top + tileRect.height / 2
      };
    }

    function placeTrain() {
      const center = tileCenter(state.position);
      els.train.style.setProperty("--tx", `${center.x - 29}px`);
      els.train.style.setProperty("--ty", `${center.y - 28}px`);
    }

    function renderStats(changed = []) {
      state.gold = roundUpTenth(state.gold);
      state.resource = roundUpTenth(state.resource);
      state.score = roundUpTenth(state.score);
      els.gold.textContent = formatNumber(state.gold);
      els.resource.textContent = formatNumber(state.resource);
      els.score.textContent = formatNumber(state.score);
      els.eventGold.textContent = formatNumber(state.gold);
      els.eventResource.textContent = formatNumber(state.resource);
      els.leverCost.textContent = formatNumber(trainCost());

      if (changed.includes("gold")) bump(els.goldStat);
      if (changed.includes("resource")) bump(els.resourceStat);
      if (changed.includes("score")) bump(els.scoreStat);
      if (changed.includes("gold")) bump(els.eventGoldStat);
      if (changed.includes("resource")) bump(els.eventResourceStat);

      checkGameOver();
    }

    function canCheckGoldGameOver() {
      return !state.busy && !state.trainMoving && els.confirmOverlay.hidden;
    }

    function triggerGameOver(reason) {
      if (state.gameOver) return;
      state.gameOver = true;
      state.busy = false;
      state.draggingUpgrade = null;
      hideItemPopover();
      els.confirmOverlay.hidden = true;
      els.gameOverReason.textContent = reason;
      els.gameOverOverlay.hidden = false;
      els.spinLever.disabled = true;
      els.spinLever.classList.remove("dragging", "armed", "latched", "held");
    }

    function checkGameOver() {
      if (state.gameOver) return true;
      if (state.resource <= 0) {
        triggerGameOver("粮食耗尽，列车无法继续前进。");
        return true;
      }
      if (canCheckGoldGameOver() && state.gold < trainCost()) {
        triggerGameOver("金币不足以开启下一局，列车停摆。");
        return true;
      }
      return false;
    }

    function getItem(id) {
      return itemPool.find(item => item.id === id);
    }

    function formatNumber(value) {
      return Number.isInteger(value) ? String(value) : value.toFixed(1);
    }

    function roundUpTenth(value) {
      return Math.ceil(value * 10) / 10;
    }

    function resourceIcon(type, extraClass = "small") {
      const file = type === "gold" ? "Coin.png" : "Resources.png";
      const label = type === "gold" ? "金币" : "资源";
      return `<img class="resource-icon ${extraClass}" src="image/${file}" alt="${label}">`;
    }

    function richResourceText(text) {
      return text
        .replaceAll("{gold}", resourceIcon("gold"))
        .replaceAll("{resource}", resourceIcon("resource"));
    }

    function itemImage(item) {
      return `<img src="image/${item.image}" alt="${item.name}">`;
    }

    function scoreCardImage(card) {
      return `<img src="image/Item/${card.image}" alt="${card.name}">`;
    }

    function countUpgrade(id) {
      return state.upgrades.filter(itemId => itemId === id).length;
    }

    function citySupplyUses() {
      return 1 + countUpgrade("gold_card");
    }

    function goldCost(baseCost) {
      const crisisCount = state.disasterCards.filter(id => id === "financial_crisis").length;
      return roundUpTenth(baseCost * (1 + crisisCount * .5));
    }

    function trainCost() {
      return goldCost(5);
    }

    function calculateReelMax() {
      state.reelMax = Math.max(2, 5 - countUpgrade("recycle"));
    }

    function tileCoatings(index) {
      return state.tileCoatings[index] || [];
    }

    function hasCoating(index, type) {
      return tileCoatings(index).some(coating => coating.type === type);
    }

    function addTileCoating(index, type) {
      const coatings = tileCoatings(index);
      if (coatings.length >= 4) return false;
      if (type === "harvest" && coatings.some(coating => coating.type === "harvest")) return false;
      if (type === "treasure" && coatings.some(coating => coating.type === "treasure")) return false;
      coatings.push({ type });
      return true;
    }

    function renderTileCoatings() {
      boardData.forEach((_, index) => {
        const node = tileNode(index);
        if (!node) return;
        const holder = node.querySelector(".tile-coatings");
        if (!holder) return;
        holder.innerHTML = tileCoatings(index).map((coating, coatingIndex) =>
          `<span class="tile-coating ${coating.type}" style="--coating-index:${coatingIndex};"></span>`
        ).join("");
        node.classList.toggle("has-zombie", hasCoating(index, "zombie"));
        node.classList.toggle("has-harvest", hasCoating(index, "harvest"));
      });
    }

    function omenCardImage(card) {
      return `<img src="image/${card.image}" alt="${card.name}">`;
    }

    function getDisasterCard(id) {
      return disasterCardPool.find(card => card.id === id);
    }

    function getGospelCard(id) {
      return gospelCardPool.find(card => card.id === id);
    }

    function renderOmenStacks() {
      els.disasterCardStack.innerHTML = state.disasterCards.map((id, index) => {
        const card = getDisasterCard(id);
        if (!card) return "";
        return `<div class="omen-stack-card disaster-card" data-omen-kind="disaster" data-omen-id="${card.id}" style="--stack-index:${index};" title="${card.name}">${omenCardImage(card)}</div>`;
      }).join("");
      els.gospelCardStack.innerHTML = state.gospelCards.map((id, index) => {
        const card = getGospelCard(id);
        if (!card) return "";
        return `<div class="omen-stack-card gospel-card" data-omen-kind="gospel" data-omen-id="${card.id}" style="--stack-index:${index};" title="${card.name}">${omenCardImage(card)}</div>`;
      }).join("");
    }

    function calculateEffectiveMultiplier(baseMultiplier = state.multiplier) {
      let result = baseMultiplier;
      state.upgrades.forEach(itemId => {
        if (itemId === "fuel") result *= 1.5;
        if (itemId === "exhaust") result += 0.5;
      });
      state.effectiveMultiplier = result;
      return result;
    }

    function calculateBaseMultiplier() {
      let result = 1;
      state.upgrades.forEach(itemId => {
        if (itemId === "fuel") result *= 1.5;
        if (itemId === "exhaust") result += 0.5;
      });
      return result;
    }

    function showBaseMultiplier() {
      state.multiplier = 1;
      state.effectiveMultiplier = calculateBaseMultiplier();
      els.multiplier.textContent = `${formatNumber(state.effectiveMultiplier)}x`;
    }

    function drawShopItems() {
      const pool = [...itemPool];
      state.shopItems = [];
      state.boughtShopItemsThisCity = [];
      while (state.shopItems.length < 2 && pool.length) {
        const index = randInt(0, pool.length - 1);
        state.shopItems.push(pool.splice(index, 1)[0].id);
      }
    }

    function drawScoreCard() {
      state.scoreCard = scoreCardPool[randInt(0, scoreCardPool.length - 1)].id;
    }

    function renderUpgrades() {
      els.upgradeSlots.forEach((slot, index) => {
        const item = getItem(state.upgrades[index]);
        slot.innerHTML = item ? upgradeCardHtml(item) : "";
      });
      calculateReelMax();
      showBaseMultiplier();
    }

    function upgradeCardHtml(item) {
      const hangStyles = {
        gold_card: "--card-tilt:-4deg;--card-x:-2px;--card-top:9px;--sway-delay:-.4s;--sway-speed:3.4s;--sway-angle:2.4deg;",
        fuel: "--card-tilt:3deg;--card-x:2px;--card-top:7px;--sway-delay:-1.1s;--sway-speed:3.1s;--sway-angle:2deg;",
        exhaust: "--card-tilt:-2deg;--card-x:1px;--card-top:10px;--sway-delay:-.8s;--sway-speed:3.6s;--sway-angle:2.2deg;",
        hotline: "--card-tilt:4deg;--card-x:-1px;--card-top:8px;--sway-delay:-1.6s;--sway-speed:3.2s;--sway-angle:2.5deg;",
        recycle: "--card-tilt:-5deg;--card-x:3px;--card-top:9px;--sway-delay:-.2s;--sway-speed:3.8s;--sway-angle:1.9deg;",
        filter: "--card-tilt:2deg;--card-x:-2px;--card-top:8px;--sway-delay:-1.3s;--sway-speed:3.5s;--sway-angle:2.1deg;"
      };
      return `<div class="upgrade-card" style="${hangStyles[item.id] || ""}" data-slot-card="true" data-item-id="${item.id}"><div class="card-icon">${itemImage(item)}</div><div class="card-name">${item.name}</div></div>`;
    }

    function renderLandEvent() {
      const current = boardData[state.position];
      const isCity = current.type === "city";
      els.spinLever.disabled = state.gameOver || state.busy || state.trainMoving || state.gold < trainCost();
      if (state.gameOver) return;
      hideItemPopover();
      els.landEventPanel.classList.toggle("single-event", Boolean(state.pendingFarm));

      if (state.pendingFarm) {
        els.landEventPanel.hidden = false;
        els.eventResourceRow.hidden = false;
        els.playArea.classList.add("blurred");
        renderFarmEvent();
        renderShop(false);
        renderScoreCard(false);
        return;
      }

      if (!isCity) {
        closeLandEvent();
        return;
      }

      els.landEventPanel.hidden = false;
      els.landEventPanel.classList.remove("single-event");
      els.eventResourceRow.hidden = false;
      els.playArea.classList.add("blurred");
      renderService("city");
      renderShop(isCity);
      renderScoreCard(isCity);
    }

    async function closeLandEvent(options = {}) {
      const shouldRevealScoreCards = !options.skipScoreReveal && state.pendingScoreCards.length > 0;
      const revealCenter = shouldRevealScoreCards ? rectCenter(els.landEventPanel) : null;
      els.landEventPanel.hidden = true;
      els.eventResourceRow.hidden = true;
      els.landEventPanel.classList.remove("single-event");
      els.shopSection.hidden = false;
      els.scoreCardSection.hidden = false;
      els.playArea.classList.remove("blurred");
      hideItemPopover();
      if (!options.skipScoreReveal && state.pendingScoreCards.length > 0) {
        await playPendingScoreCards(revealCenter);
      }
    }

    function openStoppedTilePanel(index, event = null) {
      if (event) event.stopPropagation();
      if (Date.now() < suppressTileOpenUntil) return;
      if (state.busy || state.trainMoving || index !== state.position) return;

      const current = boardData[index];
      if (current.type === "city") {
        if (!state.shopItems.length) drawShopItems();
        if (!state.scoreCard) drawScoreCard();
        state.pendingFarm = null;
        renderLandEvent();
      }

      if (current.type === "farm") {
        openFarmEvent(index);
      }
    }

    function renderService(type) {
      const isCity = type === "city";
      if (!isCity) {
        renderFarmEvent();
        return;
      }

      const title = "城市服务";
      const name = "补给站";
      const serviceCost = goldCost(10);
      const cost = `${formatNumber(serviceCost)} ${resourceIcon("gold")}`;
      const gain = 5 * state.effectiveMultiplier;
      const rewardType = "resource";
      const uses = isCity ? citySupplyUses() : 1;
      const used = state.serviceUses >= uses;
      const affordable = state.gold >= serviceCost;

      els.serviceSection.innerHTML = `
        <h3 class="event-title">${title}</h3>
        <div class="service-row city-service">
          <div class="service-main">
            <span class="service-name">${name}</span>
            <span class="service-reward">+${formatNumber(gain)} ${resourceIcon(rewardType)}</span>
            <span class="service-uses">剩余 ${Math.max(0, uses - state.serviceUses)} / ${uses}</span>
          </div>
          <button class="btn" data-service="${type}" ${used || !affordable || state.busy ? "disabled" : ""}>使用<span class="btn-cost">${cost}</span></button>
        </div>
      `;
    }

    function renderFarmEvent() {
      const farm = state.pendingFarm || {
        base: state.farmBaseResource,
        multiplier: state.effectiveMultiplier,
        invested: false
      };
      const result = farm.base * farm.multiplier;
      els.serviceSection.innerHTML = `
        <h3 class="event-title">农田</h3>
        <div class="service-row farm-service">
          <div class="service-main">
            <span class="service-name">作物收获</span>
            <span class="service-reward">${rewardText(farm.base, farm.multiplier, result, "resource")}</span>
            <span class="service-uses">基础资源 ${formatNumber(farm.base)} / 经过倍率 ${formatNumber(farm.multiplier)}x</span>
          </div>
          <div class="farm-actions">
            <button class="btn" data-farm-action="harvest">收获<span class="btn-cost">+${formatNumber(result)} ${resourceIcon("resource")}</span></button>
            <button class="btn" data-farm-action="carry">留到下次</button>
            <button class="btn" data-farm-action="invest" ${farm.invested || state.resource < 1 ? "disabled" : ""}>投入<span class="btn-cost">1 ${resourceIcon("resource")}</span></button>
          </div>
        </div>
      `;
    }

    function renderShop(showShop) {
      if (!showShop) {
        els.shopSection.hidden = true;
        els.shopSection.innerHTML = "";
        return;
      }

      els.shopSection.hidden = false;
      const items = state.shopItems.map(id => getItem(id)).filter(Boolean);
      els.shopSection.innerHTML = `
        <h3 class="event-title">强化商店</h3>
        <div class="shop-grid">
          ${items.map(item => {
            const bought = state.boughtShopItemsThisCity.includes(item.id);
            return `
            <div class="shop-item" data-shop-info="${item.id}" tabindex="0" role="group" aria-label="${item.name}">
              <div class="shop-icon" aria-hidden="true">${itemImage(item)}</div>
              <div class="shop-name">${item.name}</div>
              <button class="btn shop-buy" data-buy-item="${item.id}" ${bought || state.gold < goldCost(item.price) || firstEmptyUpgradeSlot() < 0 || state.busy ? "disabled" : ""}>${bought ? "已购买" : "购买"}<span class="btn-cost">${formatNumber(goldCost(item.price))} ${resourceIcon("gold")}</span></button>
            </div>
          `}).join("")}
        </div>
      `;
    }

    function getScoreCard(id) {
      return scoreCardPool.find(card => card.id === id);
    }

    function renderScoreCard(showCard) {
      if (!showCard) {
        els.scoreCardSection.hidden = true;
        els.scoreCardSection.innerHTML = "";
        return;
      }

      els.scoreCardSection.hidden = false;
      const card = getScoreCard(state.scoreCard);
      if (!card) {
        els.scoreCardSection.innerHTML = `<h3 class="event-title">城市宝库</h3>`;
        return;
      }
      els.scoreCardSection.innerHTML = `
        <h3 class="event-title">城市宝库</h3>
        <div class="score-card-shop">
          <div class="score-card plated" data-score-info="${card.id}" tabindex="0" role="group" aria-label="${card.name}">
            <div class="score-card-icon">${scoreCardImage(card)}</div>
            <div class="score-card-name">${card.name}</div>
          </div>
          <button class="btn score-buy" data-buy-score-card="${card.id}" ${state.gold < goldCost(card.price) || state.busy ? "disabled" : ""}>购买<span class="btn-cost">${formatNumber(goldCost(card.price))} ${resourceIcon("gold")}</span></button>
        </div>
      `;
    }

    function setBusy(value) {
      if (state.gameOver && value) return;
      state.busy = value;
      els.spinLever.disabled = state.gameOver || value || state.gold < trainCost();
      els.resetBtn.disabled = value;
      renderLandEvent();
    }

    function shakeSlotMachine() {
      els.slotMachine.classList.remove("shake");
      void els.slotMachine.offsetWidth;
      els.slotMachine.classList.add("shake");
      setTimeout(() => els.slotMachine.classList.remove("shake"), 480);
    }

    function setEngineIdle(value) {
      if (engineIdleTimer) {
        clearTimeout(engineIdleTimer);
        engineIdleTimer = null;
      }
      els.centerRig.classList.toggle("idle", value);
    }

    function resumeEngineIdleSoon(delay = 1000) {
      if (engineIdleTimer) clearTimeout(engineIdleTimer);
      engineIdleTimer = setTimeout(() => {
        engineIdleTimer = null;
        if (state.busy) {
          resumeEngineIdleSoon(120);
          return;
        }
        setEngineIdle(true);
      }, delay);
    }

    function popMultiplier() {
      if (multiplierHotTimer) clearTimeout(multiplierHotTimer);
      els.multiplier.classList.remove("hot", "scoring-2", "scoring-3");
      void els.multiplier.offsetWidth;
      els.multiplier.classList.add("hot");
      multiplierHotTimer = setTimeout(() => {
        els.multiplier.classList.remove("hot");
        multiplierHotTimer = null;
      }, 820);
    }

    function popMatchMultiplier(text, strong = false) {
      const node = document.createElement("div");
      node.className = `match-pop ${strong ? "strong" : ""}`;
      node.textContent = text;
      els.multiplier.appendChild(node);
      setTimeout(() => node.remove(), strong ? 920 : 720);
    }

    function setMultiplierScoring(value) {
      els.multiplier.classList.remove("scoring-2", "scoring-3");
      if (value) {
        if (!state.roundMultiplierIncreased) return;
        if (state.multiplier < 2) return;
        if (multiplierHotTimer) {
          clearTimeout(multiplierHotTimer);
          multiplierHotTimer = null;
        }
        els.multiplier.classList.remove("hot");
        els.multiplier.classList.add(state.multiplier >= 6 ? "scoring-3" : "scoring-2");
      }
    }

    function addLog(text) {
      const entry = document.createElement("div");
      entry.className = "log-entry";
      entry.innerHTML = richResourceText(text);
      els.log.prepend(entry);
      while (els.log.children.length > 12) {
        els.log.removeChild(els.log.lastElementChild);
      }
    }

    function confirmIfTrainWouldBeStuck(cost) {
      if (state.gold - cost >= trainCost()) return Promise.resolve(true);
      els.confirmMessage.textContent = "若进行此操作，金币将不足以推进列车";
      els.confirmOverlay.hidden = false;
      return new Promise(resolve => {
        const cleanup = (result) => {
          els.confirmOverlay.hidden = true;
          els.confirmOk.removeEventListener("click", onOk);
          els.confirmCancel.removeEventListener("click", onCancel);
          resolve(result);
        };
        const onOk = () => cleanup(true);
        const onCancel = () => cleanup(false);
        els.confirmOk.addEventListener("click", onOk);
        els.confirmCancel.addEventListener("click", onCancel);
      });
    }

    function toggleLog() {
      const collapsed = els.logPanel.classList.toggle("collapsed");
      els.logToggle.setAttribute("aria-expanded", String(!collapsed));
    }

    function bump(node) {
      node.classList.remove("bump");
      void node.offsetWidth;
      node.classList.add("bump");
    }

    function spendBump(node) {
      node.classList.remove("spend");
      void node.offsetWidth;
      node.classList.add("spend");
    }

    function glow(index, className) {
      const node = tileNode(index);
      node.classList.remove(className);
      void node.offsetWidth;
      node.classList.add(className);
      setTimeout(() => node.classList.remove(className), 900);
    }

    function flashAllDangerTiles() {
      boardData.forEach((tile, index) => {
        if (!hasCoating(index, "zombie")) return;
        const node = tileNode(index);
        node.classList.remove("lap-danger-flash");
        void node.offsetWidth;
        node.classList.add("lap-danger-flash");
        setTimeout(() => node.classList.remove("lap-danger-flash"), 820);
      });
    }

    function renderDangerBadges() {
      boardData.forEach((tile, index) => {
        if (!hasCoating(index, "zombie")) return;
        const node = tileNode(index);
        let badge = node.querySelector(".danger-multiplier-badge");
        if (!badge) {
          badge = document.createElement("span");
          badge.className = "danger-multiplier-badge";
          node.appendChild(badge);
        } else {
          badge.classList.remove("danger-multiplier-badge");
          void badge.offsetWidth;
          badge.classList.add("danger-multiplier-badge");
        }
        badge.textContent = `${formatNumber(state.dangerLossMultiplier)}x`;
      });
    }

    function clearDangerBadges() {
      els.board.querySelectorAll(".danger-multiplier-badge").forEach(node => node.remove());
    }

    async function showLapNotice(text = `已完成第${state.lap}圈`, duration = 1000) {
      els.lapNotice.textContent = text;
      els.lapNotice.hidden = false;
      await wait(duration);
      els.lapNotice.hidden = true;
    }

    async function resolveLapComplete() {
      state.lap += 1;
      await showLapNotice(`已完成第${state.lap}圈`);
      await showLapNotice("灾厄", 760);
      await dealOmenCard(randomExcluding(disasterCardPool, state.lastDisasterCard), "disaster");
      await showLapNotice("福音", 760);
      await dealOmenCard(randomExcluding(gospelCardPool, state.lastGospelCard), "gospel");
    }

    function spawnTrail(index) {
      const center = tileCenter(index);
      const trail = document.createElement("div");
      trail.className = "trail";
      trail.style.left = `${center.x - 18}px`;
      trail.style.top = `${center.y - 14}px`;
      els.board.appendChild(trail);
      setTimeout(() => trail.remove(), 650);
    }

    function fly(index, text, resourceType, direction, offsetX = 0, offsetY = -4) {
      const center = tileCenter(index);
      const node = document.createElement("div");
      node.className = `floating ${resourceType}-change ${direction}`;
      node.innerHTML = text;
      node.style.left = `${center.x + offsetX}px`;
      node.style.top = `${center.y + offsetY}px`;
      els.board.appendChild(node);
      setTimeout(() => node.remove(), 1600);
    }

    function rewardText(base, multiplier, result, label) {
      if (label === "score" || label === "积分") {
        return `<span class="reward-formula score-formula"><span class="formula-base">${base}</span><span class="formula-mult">×${formatNumber(multiplier)}</span><span class="formula-eq">=</span><span class="formula-result">${formatNumber(result)}</span><span class="formula-unit">积分</span></span>`;
      }
      const type = label === "gold" || label === "金币" ? "gold" : "resource";
      return `<span class="reward-formula"><span class="formula-base">${base}</span><span class="formula-mult">×${formatNumber(multiplier)}</span><span class="formula-eq">=</span><span class="formula-result">${formatNumber(result)}</span><span class="formula-unit">${resourceIcon(type)}</span></span>`;
    }

    function lossText(amount, label) {
      const type = label === "gold" || label === "金币" ? "gold" : "resource";
      return `-${amount} ${resourceIcon(type)}`;
    }

    function scoreText(amount) {
      return `<span class="reward-formula score-formula"><span class="formula-result">+${formatNumber(amount)}</span><span class="formula-unit">积分</span></span>`;
    }

    function scoreCardMiniHtml(card) {
      return `<div class="score-stack-card" title="${card.name}">${scoreCardImage(card)}</div>`;
    }

    function renderScoreCardStack() {
      els.scoreCardStack.innerHTML = state.collectedScoreCards.map((cardId, index) => {
        const card = getScoreCard(cardId);
        if (!card) return "";
        return `<div class="score-stack-card" style="--stack-index:${index};" title="${card.name}">${scoreCardImage(card)}</div>`;
      }).join("");
    }

    function rectCenter(node) {
      const rect = node.getBoundingClientRect();
      return {
        x: rect.left + rect.width / 2,
        y: rect.top + rect.height / 2
      };
    }

    function boardPointToViewport(point) {
      const boardRect = els.board.getBoundingClientRect();
      return {
        x: boardRect.left + point.x,
        y: boardRect.top + point.y
      };
    }

    function viewportPointForTile(index) {
      return boardPointToViewport(tileCenter(index));
    }

    function flyOrb(from, to, type = "gold", delay = 0) {
      setTimeout(() => {
        const node = document.createElement("div");
        const isGold = type === "gold";
        node.className = `orb ${isGold ? "gold-orb" : "resource-orb"}`;
        node.innerHTML = resourceIcon(isGold ? "gold" : "resource", "small");
        node.style.setProperty("--sx", `${from.x}px`);
        node.style.setProperty("--sy", `${from.y}px`);
        node.style.setProperty("--dx", `${to.x - from.x}px`);
        node.style.setProperty("--dy", `${to.y - from.y}px`);
        document.body.appendChild(node);
        setTimeout(() => node.remove(), 760);
      }, delay);
    }

    function flyMany(from, to, type, amount) {
      const count = Math.max(1, Math.min(8, amount));
      for (let i = 0; i < count; i++) {
        flyOrb(
          { x: from.x + (Math.random() - .5) * 18, y: from.y + (Math.random() - .5) * 18 },
          { x: to.x + (Math.random() - .5) * 26, y: to.y + (Math.random() - .5) * 22 },
          type,
          i * 55
        );
      }
    }

    function queueScoreCard(card, gain) {
      state.pendingScoreCards.push({
        id: card.id,
        gain: roundUpTenth(gain)
      });
    }

    async function playScoreCardReveal(card, startPoint, gain = 0) {
      const scoreRect = els.scoreStat.getBoundingClientRect();
      const node = document.createElement("div");
      node.className = "score-card-reveal";
      node.innerHTML = `
        <div class="score-card plated">
          <div class="score-card-icon">${scoreCardImage(card)}</div>
          <div class="score-card-name">${card.name}</div>
        </div>
      `;
      node.style.setProperty("--sx", `${startPoint.x}px`);
      node.style.setProperty("--sy", `${startPoint.y}px`);
      node.style.setProperty("--ax", `${scoreRect.right - 8}px`);
      node.style.setProperty("--ay", `${scoreRect.top - 64}px`);
      node.style.setProperty("--tx", `${scoreRect.right - 8}px`);
      node.style.setProperty("--ty", `${scoreRect.top + 30}px`);
      document.body.appendChild(node);
      await wait(1120);
      node.classList.add("behind-score");
      await wait(980);
      node.remove();
      state.collectedScoreCards.push(card.id);
      renderScoreCardStack();
      if (gain > 0) {
        state.score += gain;
        renderStats(["score"]);
        bump(els.scoreStat);
      }
    }

    async function playPendingScoreCards(startPoint = null) {
      const cards = state.pendingScoreCards.splice(0).map(entry => {
        const cardId = typeof entry === "string" ? entry : entry.id;
        const card = getScoreCard(cardId);
        if (!card) return null;
        return {
          card,
          gain: typeof entry === "string" ? 0 : entry.gain
        };
      }).filter(Boolean);
      if (!cards.length) return;
      hideItemPopover();
      const center = startPoint || { x: window.innerWidth / 2, y: window.innerHeight / 2 };
      for (const entry of cards) {
        await playScoreCardReveal(entry.card, center, entry.gain);
        await wait(120);
      }
    }

    function omenStackTarget(kind) {
      const stack = kind === "disaster" ? els.disasterCardStack : els.gospelCardStack;
      const rect = stack.getBoundingClientRect();
      const count = kind === "disaster" ? state.disasterCards.length : state.gospelCards.length;
      return {
        x: rect.left + 50 + count * 16,
        y: rect.bottom - 68
      };
    }

    async function playOmenCardReveal(card, kind) {
      const target = omenStackTarget(kind);
      const node = document.createElement("div");
      node.className = `omen-card-reveal ${kind === "disaster" ? "disaster-card" : "gospel-card"}`;
      node.innerHTML = `
        <div class="omen-reveal-card">
          <div class="omen-reveal-icon">${omenCardImage(card)}</div>
          <div class="omen-reveal-name">${card.name}</div>
          <div class="omen-reveal-desc">${card.description}</div>
        </div>
      `;
      node.style.setProperty("--sx", `${window.innerWidth / 2}px`);
      node.style.setProperty("--sy", `${window.innerHeight / 2}px`);
      node.style.setProperty("--tx", `${target.x}px`);
      node.style.setProperty("--ty", `${target.y}px`);
      document.body.appendChild(node);
      await wait(4800);
      node.remove();
    }

    function applyDisasterCard(card) {
      state.disasterCards.push(card.id);
      if (card.id === "zombie_siege") {
        state.dangerLossMultiplier = roundUpTenth(state.dangerLossMultiplier + .2);
        flashAllDangerTiles();
        renderDangerBadges();
        addLog(`灾厄 ${card.name}：所有丧尸镀层资源消耗倍率提升至 ${formatNumber(state.dangerLossMultiplier)}x。`);
      }
      if (card.id === "financial_crisis") {
        addLog(`灾厄 ${card.name}：所有金币开销倍率 +0.5。`);
      }
      renderStats();
      renderOmenStacks();
    }

    function applyGospelCard(card) {
      state.gospelCards.push(card.id);
      if (card.id === "rain_blessing") {
        const candidates = boardData
          .map((_, index) => index)
          .filter(index => !hasCoating(index, "harvest") && tileCoatings(index).length < 4);
        for (let i = candidates.length - 1; i > 0; i--) {
          const j = randInt(0, i);
          [candidates[i], candidates[j]] = [candidates[j], candidates[i]];
        }
        const targets = candidates.slice(0, 2);
        targets.forEach(index => {
          addTileCoating(index, "harvest");
          glow(index, "stop-glow");
        });
        renderTileCoatings();
        addLog(`福音 ${card.name}：${targets.length} 个格子获得收获镀层。`);
      }
      if (card.id === "deep_dig") {
        const candidates = boardData
          .map((_, index) => index)
          .filter(index => !hasCoating(index, "treasure") && tileCoatings(index).length < 4);
        for (let i = candidates.length - 1; i > 0; i--) {
          const j = randInt(0, i);
          [candidates[i], candidates[j]] = [candidates[j], candidates[i]];
        }
        const targets = candidates.slice(0, 2);
        targets.forEach(index => {
          addTileCoating(index, "treasure");
          glow(index, "stop-glow");
        });
        renderTileCoatings();
        addLog(`福音 ${card.name}：${targets.length} 个格子获得宝藏镀层。`);
      }
      renderOmenStacks();
    }

    async function dealOmenCard(card, kind) {
      if (!card) return;
      await playOmenCardReveal(card, kind);
      if (kind === "disaster") {
        state.lastDisasterCard = card.id;
        applyDisasterCard(card);
      } else {
        state.lastGospelCard = card.id;
        applyGospelCard(card);
      }
      await wait(360);
    }

    function burst(index) {
      const center = tileCenter(index);
      const node = document.createElement("div");
      node.className = "burst";
      node.style.left = `${center.x}px`;
      node.style.top = `${center.y}px`;
      els.board.appendChild(node);
      setTimeout(() => node.remove(), 720);
    }

    function computeMultiplier(values) {
      const counts = values.reduce((map, value) => {
        map[value] = (map[value] || 0) + 1;
        return map;
      }, {});
      const maxMatch = Math.max(...Object.values(counts));
      if (maxMatch >= 3) return 6;
      if (maxMatch === 2) return 2;
      return 1;
    }

    function maxMatchCount(values) {
      const counts = values.reduce((map, value) => {
        map[value] = (map[value] || 0) + 1;
        return map;
      }, {});
      return Math.max(...Object.values(counts));
    }

    function cityLandingCombos(position = state.position, maxValue = state.reelMax) {
      const combos = [];
      for (let a = 1; a <= maxValue; a++) {
        for (let b = 1; b <= maxValue; b++) {
          for (let c = 1; c <= maxValue; c++) {
            const steps = a + b + c;
            const target = (position + steps) % boardData.length;
            if (boardData[target].type === "city") {
              combos.push([a, b, c]);
            }
          }
        }
      }
      return combos;
    }

    function chooseRollValues() {
      if (state.cityPassMisses >= 3) {
        const combos = cityLandingCombos();
        if (combos.length > 0) {
          return {
            values: combos[randInt(0, combos.length - 1)],
            guaranteedCity: true
          };
        }
      }

      return {
        values: [
          randInt(1, state.reelMax),
          randInt(1, state.reelMax),
          randInt(1, state.reelMax)
        ],
        guaranteedCity: false
      };
    }

    async function rollReels() {
      const roll = chooseRollValues();
      const values = [];
      setEngineIdle(false);
      const baseEffectiveMultiplier = calculateBaseMultiplier();
      state.roundMultiplierIncreased = false;
      let displayedMatchCount = 1;

      for (let i = 0; i < els.reelBoxes.length; i++) {
        els.reelBoxes[i].classList.add("rolling");
        els.reelBoxes[i].classList.remove("locked");
      }

      const timers = els.reels.map((reel) => setInterval(() => {
        reel.textContent = randInt(1, state.reelMax);
      }, 70));

      for (let i = 0; i < els.reels.length; i++) {
        await wait(430 + i * 280);
        clearInterval(timers[i]);
        values[i] = roll.values[i];
        els.reels[i].textContent = values[i];
        els.reelBoxes[i].classList.remove("rolling");
        els.reelBoxes[i].classList.add("locked");
        const currentValues = values.slice(0, i + 1);
        const matchCount = maxMatchCount(currentValues);
        if (matchCount > displayedMatchCount) {
          displayedMatchCount = matchCount;
          const previewMultiplier = matchCount >= 3 ? 6 : 2;
          const previewEffectiveMultiplier = calculateEffectiveMultiplier(previewMultiplier);
          if (previewEffectiveMultiplier > baseEffectiveMultiplier) {
            state.multiplier = previewMultiplier;
            state.effectiveMultiplier = previewEffectiveMultiplier;
            state.roundMultiplierIncreased = true;
            els.multiplier.textContent = `${formatNumber(state.effectiveMultiplier)}x`;
            popMatchMultiplier(matchCount >= 3 ? "3×" : "2×", matchCount >= 3);
            popMultiplier();
          }
        }
      }

      state.lastRoll = values;
      state.multiplier = computeMultiplier(values);
      calculateEffectiveMultiplier(state.multiplier);
      const steps = values.reduce((sum, value) => sum + value, 0);
      els.multiplier.textContent = `${formatNumber(state.effectiveMultiplier)}x`;
      els.multiplier.classList.remove("hot", "scoring-2", "scoring-3");
      state.roundMultiplierIncreased = state.effectiveMultiplier > baseEffectiveMultiplier;
      if (state.multiplier > 1 && state.roundMultiplierIncreased) {
        popMultiplier();
      }
      resumeEngineIdleSoon(1000);
      return { values, steps, guaranteedCity: roll.guaranteedCity };
    }

    async function resolveDanger(index) {
      const baseLoss = chance(.7) ? 1 : 2;
      const loss = roundUpTenth(baseLoss * state.dangerLossMultiplier);
      const baseGain = chance(.7) ? 2 : 4;
      const gain = baseGain * state.effectiveMultiplier;
      const tilePoint = viewportPointForTile(index);

      state.resource = Math.max(0, state.resource - loss);
      state.gold += gain;
      flyMany(tilePoint, rectCenter(els.goldStat), "gold", gain);
      renderStats(["gold", "resource"]);
      spendBump(els.resourceStat);
      glow(index, "hit");
      fly(index, lossText(loss, "resource"), "resource", "loss", -54, -20);
      fly(index, rewardText(baseGain, state.effectiveMultiplier, gain, "gold"), "gold", "gain", 58, 10);
      burst(index);
      addLog(`经过危险格：{resource} -${formatNumber(loss)}（基础 ${baseLoss}，危险倍率 ${formatNumber(state.dangerLossMultiplier)}x），{gold} +${formatNumber(gain)}（基础 ${baseGain}，倍率 ${formatNumber(state.effectiveMultiplier)}x）。`);
      await wait(430);
    }

    async function resolveHarvestCoatings(index) {
      const harvestCount = tileCoatings(index).filter(coating => coating.type === "harvest").length;
      if (harvestCount <= 0) return;
      const baseGain = harvestCount * 2.5;
      const gain = baseGain * state.effectiveMultiplier;
      const tilePoint = viewportPointForTile(index);

      state.resource += gain;
      flyMany(tilePoint, rectCenter(els.resourceStat), "resource", gain);
      renderStats(["resource"]);
      bump(els.resourceStat);
      glow(index, "stop-glow");
      fly(index, rewardText(baseGain, state.effectiveMultiplier, gain, "resource"), "resource", "gain", 46, -30);
      addLog(`收获镀层：{resource} +${formatNumber(gain)}（基础 ${formatNumber(baseGain)}，倍率 ${formatNumber(state.effectiveMultiplier)}x）。`);
      await wait(260);
    }

    async function resolveTileCoatings(index) {
      if (hasCoating(index, "zombie")) {
        await resolveDanger(index);
      }
      await resolveHarvestCoatings(index);
    }

    async function resolveTreasureStop(index) {
      if (!hasCoating(index, "treasure")) return;
      const card = randomFrom(scoreCardPool);
      const gain = card.score * state.effectiveMultiplier;
      const startPoint = viewportPointForTile(index);

      queueScoreCard(card, gain);
      fly(index, scoreText(gain), "score", "gain", 0, -42);
      burst(index);
      addLog(`宝藏镀层：获得积分卡 ${card.name}，收纳到位后积分 +${formatNumber(gain)}（基础 ${card.score}，倍率 ${formatNumber(state.effectiveMultiplier)}x）。`);
      await playPendingScoreCards(startPoint);
    }

    async function resolvePlain(index) {
      const filters = countUpgrade("filter");
      if (filters <= 0) return;
      const baseGain = filters;
      const gain = baseGain * state.effectiveMultiplier;
      const tilePoint = viewportPointForTile(index);

      state.resource += gain;
      flyMany(tilePoint, rectCenter(els.resourceStat), "resource", gain);
      renderStats(["resource"]);
      bump(els.resourceStat);
      glow(index, "stop-glow");
      fly(index, rewardText(baseGain, state.effectiveMultiplier, gain, "resource"), "resource", "gain");
      addLog(`过滤器经过荒原：{resource} +${formatNumber(gain)}（${filters} 张过滤器，倍率 ${formatNumber(state.effectiveMultiplier)}x）。`);
      await wait(300);
    }

    function openFarmEvent(index) {
      state.pendingFarm = {
        index,
        base: state.farmBaseResource,
        multiplier: state.effectiveMultiplier,
        invested: false,
        resolve: null
      };
      renderLandEvent();
    }

    async function moveTrain(steps) {
      let missedCities = 0;
      state.trainMoving = true;
      for (let step = 0; step < steps; step++) {
        if (state.gameOver) break;
        els.train.classList.add("moving");
        await wait(115);
        if (state.gameOver) break;
        spawnTrail(state.position);
        const previousPosition = state.position;
        state.position = (state.position + 1) % boardData.length;
        placeTrain();
        await wait(180);
        els.train.classList.remove("moving");
        await wait(90);

        if (previousPosition === boardData.length - 1 && state.position === 0) {
          await resolveLapComplete();
        }

        await resolveTileCoatings(state.position);
        if (state.gameOver) break;

        if (boardData[state.position].type === "plain") {
          await resolvePlain(state.position);
        }
        if (state.gameOver) break;

        if (boardData[state.position].type === "city" && step < steps - 1) {
          missedCities += 1;
        }
      }
      els.train.classList.remove("moving");
      glow(state.position, "stop-glow");
      burst(state.position);
      state.trainMoving = false;
      return {
        missedCities,
        stoppedOnCity: boardData[state.position].type === "city"
      };
    }

    async function spinAndMove() {
      if (state.gameOver || state.busy) return;
      const cost = trainCost();
      if (state.gold < cost) {
        addLog(`{gold} 不足 ${formatNumber(cost)}，无法启动拉杆。`);
        triggerGameOver("金币不足以开启下一局，列车停摆。");
        return;
      }
      setBusy(true);
      setEngineIdle(false);
      state.gold -= cost;
      renderStats(["gold"]);
      spendBump(els.goldStat);
      shakeSlotMachine();
      state.round += 1;
      state.roundMultiplierIncreased = false;
      state.tradedThisStop = false;
      state.serviceUsed = false;
      state.serviceUses = 0;
      state.shopItems = [];
      state.scoreCard = null;
      closeLandEvent();
      els.multiplier.classList.remove("hot", "scoring-2", "scoring-3");
      addLog(`第 ${state.round} 回合开始：启动拉杆消耗 5 {gold}。`);

      const { values, steps, guaranteedCity } = await rollReels();
      addLog(`老虎机：${values.join(", ")}，移动 ${steps} 步，收益倍率 ${formatNumber(state.effectiveMultiplier)}x。${guaranteedCity ? " 进城保底触发。" : ""}`);
      await wait(250);
      setMultiplierScoring(true);
      const movement = await moveTrain(steps);
      if (state.gameOver) {
        setMultiplierScoring(false);
        showBaseMultiplier();
        resetLeverPosition();
        return;
      }

      const current = boardData[state.position];
      await resolveTreasureStop(state.position);
      if (current.type === "city") {
        state.cityPassMisses = 0;
        drawShopItems();
        drawScoreCard();
        addLog("停靠城市：强化商店、城市宝库与服务已展开。");
      } else if (current.type === "farm") {
        if (movement.missedCities > 0) {
          state.cityPassMisses += movement.missedCities;
          addLog(`经过城市但未停靠：保底计数 ${Math.min(state.cityPassMisses, 3)} / 3。`);
        }
        openFarmEvent(state.position);
        addLog(`停靠农田：基础资源 ${formatNumber(state.farmBaseResource)}，可选择收获或留到下次。`);
      } else if (current.type === "danger") {
        if (movement.missedCities > 0) {
          state.cityPassMisses += movement.missedCities;
          addLog(`经过城市但未停靠：保底计数 ${Math.min(state.cityPassMisses, 3)} / 3。`);
        }
        addLog("停在危险格：经过时已完成危险结算。");
      } else {
        if (movement.missedCities > 0) {
          state.cityPassMisses += movement.missedCities;
          addLog(`经过城市但未停靠：保底计数 ${Math.min(state.cityPassMisses, 3)} / 3。`);
        }
        addLog("停靠荒原：无额外行动。");
      }

      setBusy(false);
      setMultiplierScoring(false);
      showBaseMultiplier();
      resetLeverPosition();
      renderLandEvent();
      checkGameOver();
    }

    function setupLever() {
      let dragging = false;
      let startY = 0;
      let pull = 0;
      const maxPull = 58;
      const triggerPull = 48;

      function setPull(value) {
        pull = Math.max(0, Math.min(maxPull, value));
        els.leverStick.style.setProperty("--pull", `${-pull}px`);
        els.spinLever.classList.toggle("armed", pull >= triggerPull);
      }

      function releaseLever(shouldTrigger) {
        dragging = false;
        els.spinLever.classList.remove("dragging");
        if (shouldTrigger && !state.gameOver && !state.busy && state.gold >= trainCost()) {
          setPull(maxPull);
          els.spinLever.classList.remove("latched");
          void els.spinLever.offsetWidth;
          els.spinLever.classList.add("held", "latched");
          spinAndMove();
          return;
        }
        resetLeverPosition();
      }

      resetLeverPosition = () => {
        els.spinLever.classList.remove("held", "latched");
        els.spinLever.classList.add("returning");
        setPull(0);
        setTimeout(() => els.spinLever.classList.remove("returning", "armed"), 240);
      }

      els.spinLever.addEventListener("pointerdown", (event) => {
        if (state.gameOver || state.busy || els.spinLever.disabled || state.gold < trainCost()) return;
        dragging = true;
        startY = event.clientY;
        els.spinLever.classList.add("dragging");
        els.spinLever.setPointerCapture(event.pointerId);
      });

      els.spinLever.addEventListener("pointermove", (event) => {
        if (!dragging) return;
        setPull(startY - event.clientY);
      });

      els.spinLever.addEventListener("pointerup", () => {
        if (!dragging) return;
        releaseLever(pull >= triggerPull);
      });

      els.spinLever.addEventListener("pointercancel", () => {
        if (!dragging) return;
        releaseLever(false);
      });

      els.spinLever.addEventListener("keydown", (event) => {
        if ((event.key === "Enter" || event.key === " ") && !state.gameOver && !state.busy && state.gold >= trainCost()) {
          event.preventDefault();
          setPull(maxPull);
          setTimeout(() => releaseLever(true), 120);
        }
      });
    }

    function setupLandEventPanel() {
      els.landEventPanel.addEventListener("click", (event) => {
        const serviceButton = event.target.closest("[data-service]");
        if (serviceButton) {
          useService(serviceButton.dataset.service);
          return;
        }

        const farmButton = event.target.closest("[data-farm-action]");
        if (farmButton) {
          handleFarmAction(farmButton.dataset.farmAction);
          return;
        }

        const buyButton = event.target.closest("[data-buy-item]");
        if (buyButton) {
          buyItem(buyButton.dataset.buyItem);
          return;
        }

        const scoreBuyButton = event.target.closest("[data-buy-score-card]");
        if (scoreBuyButton) {
          buyScoreCard(scoreBuyButton.dataset.buyScoreCard);
          return;
        }

        const infoButton = event.target.closest("[data-shop-info]");
        if (infoButton) {
          showItemPopover(infoButton.dataset.shopInfo, infoButton);
        }
      });

      els.landEventPanel.addEventListener("pointerover", (event) => {
        const infoButton = event.target.closest("[data-shop-info]");
        if (infoButton) showItemPopover(infoButton.dataset.shopInfo, infoButton);

        const scoreCard = event.target.closest("[data-score-info]");
        if (scoreCard) showScoreCardPopover(scoreCard.dataset.scoreInfo, scoreCard);
      });

      els.landEventPanel.addEventListener("pointermove", (event) => {
        const scoreCard = event.target.closest("[data-score-info]");
        if (!scoreCard) return;
        tiltScoreCard(scoreCard, event);
      });

      els.landEventPanel.addEventListener("pointerout", (event) => {
        const infoButton = event.target.closest("[data-shop-info]");
        if (infoButton && event.relatedTarget?.closest("[data-shop-info]") !== infoButton && !event.relatedTarget?.closest("#itemPopover")) {
          scheduleHideItemPopover();
        }

        const scoreCard = event.target.closest("[data-score-info]");
        if (scoreCard && event.relatedTarget?.closest("[data-score-info]") !== scoreCard && !event.relatedTarget?.closest("#itemPopover")) {
          resetScoreCardTilt(scoreCard);
          scheduleHideItemPopover();
        }
      });

      els.itemPopover.addEventListener("pointerover", () => {
        if (itemPopoverHideTimer) {
          clearTimeout(itemPopoverHideTimer);
          itemPopoverHideTimer = null;
        }
      });

      els.itemPopover.addEventListener("pointerout", (event) => {
        if (!event.relatedTarget?.closest("[data-shop-info]") && !event.relatedTarget?.closest("[data-score-info]") && !event.relatedTarget?.closest("[data-slot-card]")) {
          scheduleHideItemPopover();
        }
      });

      document.addEventListener("pointerdown", (event) => {
        if (!event.target.closest("#itemPopover") && !event.target.closest("[data-shop-info]") && !event.target.closest("[data-score-info]") && !event.target.closest("[data-slot-card]")) {
          hideItemPopover();
        }
      });

      els.eventCloseBtn.addEventListener("click", async () => {
        if (state.pendingFarm) {
          state.pendingFarm = null;
          await closeLandEvent();
          return;
        }
        await closeLandEvent();
      });
    }

    function setupUpgradeDrag() {
      let drag = null;

      els.upgradeSlots.forEach(slot => {
        slot.addEventListener("pointerover", (event) => {
          const card = event.target.closest("[data-slot-card]");
          if (!card || drag) return;
          showItemPopover(card.dataset.itemId, card);
        });

        slot.addEventListener("pointerout", (event) => {
          const card = event.target.closest("[data-slot-card]");
          if (card && event.relatedTarget?.closest("[data-slot-card]") !== card && !event.relatedTarget?.closest("#itemPopover")) {
            scheduleHideItemPopover();
          }
        });

        slot.addEventListener("pointerdown", (event) => {
          const card = event.target.closest("[data-slot-card]");
          if (!card || state.busy || state.trainMoving) return;
          event.stopPropagation();
          const slotIndex = Number(slot.dataset.slot);
          const item = getItem(state.upgrades[slotIndex]);
          if (!item) return;
          hideItemPopover();

          slot.classList.add("drag-source");
          drag = { slotIndex, sourceSlot: slot, node: document.createElement("div") };
          drag.node.className = "drag-card";
          drag.node.innerHTML = `<div class="card-icon">${itemImage(item)}</div><div class="card-name">${item.name}</div>`;
          document.body.appendChild(drag.node);
          moveDragCard(event);
          slot.setPointerCapture(event.pointerId);
          event.preventDefault();
        });

        slot.addEventListener("pointermove", (event) => {
          if (!drag) return;
          event.stopPropagation();
          moveDragCard(event);
        });

        slot.addEventListener("pointerup", (event) => {
          if (!drag) return;
          event.stopPropagation();
          event.preventDefault();
          suppressTileOpenUntil = Date.now() + 350;
          const targetSlot = slotIndexAtPoint(event.clientX, event.clientY);
          const slotIndex = drag.slotIndex;
          drag.node.remove();
          if (drag.sourceSlot) drag.sourceSlot.classList.remove("drag-source");
          drag = null;
          if (targetSlot === null) {
            useOrDiscardUpgrade(slotIndex);
          } else if (targetSlot !== slotIndex) {
            moveUpgrade(slotIndex, targetSlot);
          }
        });

        slot.addEventListener("pointercancel", () => {
          if (!drag) return;
          suppressTileOpenUntil = Date.now() + 350;
          drag.node.remove();
          if (drag.sourceSlot) drag.sourceSlot.classList.remove("drag-source");
          drag = null;
        });
      });

      function moveDragCard(event) {
        drag.node.style.left = `${event.clientX}px`;
        drag.node.style.top = `${event.clientY}px`;
      }
    }

    function slotIndexAtPoint(x, y) {
      const slot = els.upgradeSlots.find(node => {
        const rect = node.getBoundingClientRect();
        return x >= rect.left && x <= rect.right && y >= rect.top && y <= rect.bottom;
      });
      return slot ? Number(slot.dataset.slot) : null;
    }

    function moveUpgrade(fromIndex, toIndex) {
      const itemId = state.upgrades[fromIndex];
      if (!itemId) return;
      state.upgrades[fromIndex] = state.upgrades[toIndex];
      state.upgrades[toIndex] = itemId;
      renderUpgrades();
      renderLandEvent();
      const item = getItem(itemId);
      addLog(`调整 ${item.name}：移动到强化插槽 ${toIndex + 1}。`);
    }

    function firstEmptyUpgradeSlot() {
      return state.upgrades.findIndex(itemId => itemId === null);
    }

    function showItemPopover(itemId, anchor) {
      const item = getItem(itemId);
      if (!item) return;
      if (itemPopoverHideTimer) {
        clearTimeout(itemPopoverHideTimer);
        itemPopoverHideTimer = null;
      }
      const rect = anchor.getBoundingClientRect();
      els.itemPopover.innerHTML = `
        <h3 class="item-popover-title">${item.name}</h3>
        <p class="item-popover-desc">${richResourceText(item.description)}</p>
      `;
      els.itemPopover.style.left = `${Math.min(rect.left + 10, window.innerWidth - 270)}px`;
      els.itemPopover.style.top = `${Math.max(16, rect.bottom + 10)}px`;
      els.itemPopover.hidden = false;
    }

    function showScoreCardPopover(cardId, anchor) {
      const card = getScoreCard(cardId);
      if (!card) return;
      if (itemPopoverHideTimer) {
        clearTimeout(itemPopoverHideTimer);
        itemPopoverHideTimer = null;
      }
      const gain = card.score * state.effectiveMultiplier;
      const rect = anchor.getBoundingClientRect();
      els.itemPopover.innerHTML = `
        <h3 class="item-popover-title">${card.name}</h3>
        <p class="item-popover-desc">本卡得分：${formatNumber(card.score)} 积分</p>
        <p class="item-popover-desc">计算式得分：${rewardText(card.score, state.effectiveMultiplier, gain, "score")}</p>
      `;
      els.itemPopover.style.left = `${Math.min(rect.left + 10, window.innerWidth - 270)}px`;
      els.itemPopover.style.top = `${Math.max(16, rect.bottom + 10)}px`;
      els.itemPopover.hidden = false;
    }

    function showOmenPopover(cardId, kind, anchor) {
      const card = kind === "disaster" ? getDisasterCard(cardId) : getGospelCard(cardId);
      if (!card) return;
      if (itemPopoverHideTimer) {
        clearTimeout(itemPopoverHideTimer);
        itemPopoverHideTimer = null;
      }
      const rect = anchor.getBoundingClientRect();
      els.itemPopover.innerHTML = `
        <h3 class="item-popover-title">${card.name}</h3>
        <p class="item-popover-desc">${card.description}</p>
      `;
      els.itemPopover.style.left = `${Math.min(rect.left + 10, window.innerWidth - 270)}px`;
      els.itemPopover.style.top = `${Math.max(16, rect.bottom + 10)}px`;
      els.itemPopover.hidden = false;
    }

    function setupOmenStackHover() {
      [els.disasterCardStack, els.gospelCardStack].forEach(stack => {
        stack.addEventListener("pointerover", (event) => {
          const card = event.target.closest("[data-omen-id]");
          if (!card) return;
          showOmenPopover(card.dataset.omenId, card.dataset.omenKind, card);
        });
        stack.addEventListener("pointerout", (event) => {
          const card = event.target.closest("[data-omen-id]");
          if (card && event.relatedTarget?.closest("[data-omen-id]") !== card && !event.relatedTarget?.closest("#itemPopover")) {
            scheduleHideItemPopover();
          }
        });
      });
    }

    function tiltScoreCard(card, event) {
      const rect = card.getBoundingClientRect();
      const x = (event.clientX - rect.left) / rect.width - .5;
      const y = (event.clientY - rect.top) / rect.height - .5;
      card.style.setProperty("--tilt-x", `${(-y * 18).toFixed(2)}deg`);
      card.style.setProperty("--tilt-y", `${(x * 22).toFixed(2)}deg`);
      card.style.setProperty("--tilt-z", `${(x * 4).toFixed(2)}deg`);
      card.style.setProperty("--foil-x", `${(-8 + x * 30).toFixed(1)}%`);
      card.style.setProperty("--foil-y", `${(y * 20).toFixed(1)}%`);
      card.style.setProperty("--foil-angle", `${(118 + x * 24 - y * 10).toFixed(1)}deg`);
      card.style.setProperty("--foil-rotate", `${(x * 5).toFixed(2)}deg`);
    }

    function resetScoreCardTilt(card) {
      card.style.removeProperty("--tilt-x");
      card.style.removeProperty("--tilt-y");
      card.style.removeProperty("--tilt-z");
      card.style.removeProperty("--foil-x");
      card.style.removeProperty("--foil-y");
      card.style.removeProperty("--foil-angle");
      card.style.removeProperty("--foil-rotate");
    }

    function scheduleHideItemPopover() {
      if (itemPopoverHideTimer) clearTimeout(itemPopoverHideTimer);
      itemPopoverHideTimer = setTimeout(() => {
        hideItemPopover();
      }, 90);
    }

    function hideItemPopover() {
      if (itemPopoverHideTimer) {
        clearTimeout(itemPopoverHideTimer);
        itemPopoverHideTimer = null;
      }
      els.itemPopover.hidden = true;
    }

    async function buyItem(itemId) {
      const item = getItem(itemId);
      const slot = firstEmptyUpgradeSlot();
      const cost = item ? goldCost(item.price) : 0;
      if (!item || state.boughtShopItemsThisCity.includes(item.id) || slot < 0 || state.gold < cost || state.busy) return;
      if (!(await confirmIfTrainWouldBeStuck(cost))) return;
      state.gold -= cost;
      state.upgrades[slot] = item.id;
      state.boughtShopItemsThisCity.push(item.id);
      renderStats(["gold"]);
      spendBump(els.goldStat);
      renderUpgrades();
      renderLandEvent();
      hideItemPopover();
      addLog(`购买 ${item.name}：{gold} -${formatNumber(cost)}，进入强化插槽 ${slot + 1}。`);
    }

    async function buyScoreCard(cardId) {
      const card = getScoreCard(cardId);
      const cost = card ? goldCost(card.price) : 0;
      if (!card || state.scoreCard !== card.id || state.gold < cost || state.busy) return;
      if (!(await confirmIfTrainWouldBeStuck(cost))) return;

      state.gold -= cost;
      const gain = card.score * state.effectiveMultiplier;
      state.scoreCard = null;
      queueScoreCard(card, gain);
      renderStats(["gold"]);
      spendBump(els.goldStat);
      fly(state.position, scoreText(gain), "score", "gain", 0, -42);
      burst(state.position);
      addLog(`购买积分卡 ${card.name}：{gold} -${formatNumber(cost)}，收纳到位后积分 +${formatNumber(gain)}（基础 ${card.score}，倍率 ${formatNumber(state.effectiveMultiplier)}x）。`);
      renderLandEvent();
    }

    function finishFarmChoice() {
      const farm = state.pendingFarm;
      if (!farm) return;
      const resolve = farm.resolve;
      state.pendingFarm = null;
      if (resolve) resolve();
    }

    function handleFarmAction(action) {
      const farm = state.pendingFarm;
      if (!farm) return;

      if (action === "invest") {
        if (farm.invested || state.resource < 1) return;
        state.resource -= 1;
        farm.base += 1;
        farm.invested = true;
        state.farmBaseResource = farm.base;
        renderStats(["resource"]);
        spendBump(els.resourceStat);
        addLog(`农田投入：{resource} -1，基础资源提升至 ${formatNumber(state.farmBaseResource)}。`);
        renderLandEvent();
        return;
      }

      const gain = farm.base * farm.multiplier;
      if (action === "harvest") {
        state.resource += gain;
        state.farmBaseResource = 5;
        const tilePoint = viewportPointForTile(farm.index);
        flyMany(tilePoint, rectCenter(els.resourceStat), "resource", gain);
        renderStats(["resource"]);
        bump(els.resourceStat);
        fly(farm.index, rewardText(farm.base, farm.multiplier, gain, "resource"), "resource", "gain");
        burst(farm.index);
        addLog(`农田收获：{resource} +${formatNumber(gain)}（基础 ${formatNumber(farm.base)}，经过倍率 ${formatNumber(farm.multiplier)}x），基础资源重置为 5。`);
        finishFarmChoice();
      }

      if (action === "carry") {
        state.farmBaseResource = gain;
        addLog(`农田留存：未收获，${formatNumber(gain)} 计入下一轮基础资源。`);
        finishFarmChoice();
      }
    }

    async function useService(type) {
      const current = boardData[state.position];
      const maxUses = type === "city" && current.type === "city" ? citySupplyUses() : 1;
      if (state.busy || state.serviceUses >= maxUses) return;
      const tilePoint = viewportPointForTile(state.position);

      const serviceCost = goldCost(10);
      if (type === "city" && current.type === "city" && state.gold >= serviceCost) {
        if (!(await confirmIfTrainWouldBeStuck(serviceCost))) return;
        state.gold -= serviceCost;
        const gain = 5 * state.effectiveMultiplier;
        state.resource += gain;
        state.serviceUses += 1;
        state.serviceUsed = state.serviceUses >= maxUses;
        flyMany(tilePoint, rectCenter(els.resourceStat), "resource", gain);
        renderStats(["gold", "resource"]);
        spendBump(els.goldStat);
        fly(state.position, rewardText(5, state.effectiveMultiplier, gain, "resource"), "resource", "gain");
        burst(state.position);
        addLog(`城市服务：{gold} -${formatNumber(serviceCost)}，{resource} +${formatNumber(gain)}（倍率 ${formatNumber(state.effectiveMultiplier)}x）。`);
      }

      renderLandEvent();
    }

    function useOrDiscardUpgrade(slotIndex) {
      const itemId = state.upgrades[slotIndex];
      const item = getItem(itemId);
      if (!item) return;

      if (item.kind === "usable" && item.id === "hotline") {
        state.resource += 10;
        renderStats(["resource"]);
        bump(els.resourceStat);
        addLog(`使用 ${item.name}：{resource} +10。`);
      } else {
        addLog(`丢弃 ${item.name}。`);
      }

      state.upgrades[slotIndex] = null;
      renderUpgrades();
    }

    function reset() {
      state.gold = 10;
      state.resource = 20;
      state.score = 0;
      state.position = 0;
      state.multiplier = 1;
      state.effectiveMultiplier = 1;
      state.roundMultiplierIncreased = false;
      state.reelMax = 5;
      state.lastRoll = [1, 1, 1];
      state.busy = false;
      state.trainMoving = false;
      state.gameOver = false;
      state.tradedThisStop = false;
      state.round = 0;
      state.shopItems = [];
      state.boughtShopItemsThisCity = [];
      state.scoreCard = null;
      state.pendingScoreCards = [];
      state.collectedScoreCards = [];
      state.disasterCards = [];
      state.gospelCards = [];
      state.lastDisasterCard = null;
      state.lastGospelCard = null;
      state.tileCoatings = makeInitialCoatings();
      state.serviceUsed = false;
      state.serviceUses = 0;
      state.cityPassMisses = 0;
      state.lap = 0;
      state.dangerLossMultiplier = 1;
      state.farmBaseResource = 5;
      state.pendingFarm = null;
      state.upgrades = [null, null, null, null];
      els.gameOverOverlay.hidden = true;
      els.confirmOverlay.hidden = true;
      els.resetBtn.disabled = false;
      els.spinLever.classList.remove("dragging", "armed", "latched", "held");
      resetLeverPosition();
      closeLandEvent();

      els.reels.forEach((reel, index) => reel.textContent = state.lastRoll[index]);
      els.reelBoxes.forEach(reel => reel.classList.remove("rolling", "locked"));
      els.multiplier.classList.remove("hot", "scoring-2", "scoring-3");
      showBaseMultiplier();
      setEngineIdle(true);
      els.lapNotice.hidden = true;
      clearDangerBadges();
      els.log.innerHTML = "";
      renderTileCoatings();
      renderUpgrades();
      renderScoreCardStack();
      renderOmenStacks();
      renderStats();
      placeTrain();
      renderLandEvent();
      addLog(`原型已重置：${resourceIcon("gold")} 10，${resourceIcon("resource")} 20。拉杆每次消耗 5 ${resourceIcon("gold")}。`);
    }

    buildBoard();
    renderUpgrades();
    renderScoreCardStack();
    renderOmenStacks();
    placeTrain();
    renderStats();
    renderLandEvent();
    setEngineIdle(true);
    addLog(`准备就绪：上推拉杆发车，每次消耗 5 ${resourceIcon("gold")}。`);

    setupLever();
    setupLandEventPanel();
    setupUpgradeDrag();
    setupOmenStackHover();
    els.logToggle.addEventListener("click", toggleLog);
    els.retryBtn.addEventListener("click", reset);
    els.resetBtn.addEventListener("click", reset);
    window.addEventListener("resize", placeTrain);
