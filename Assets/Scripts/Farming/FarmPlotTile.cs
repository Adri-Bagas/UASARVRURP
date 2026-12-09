using System.Collections.Generic;
using CozyValley.Core;
using CozyValley.Economy;
using CozyValley.Interaction;
using CozyValley.Player;
using CozyValley.TimeSystem;
using UnityEngine;

namespace CozyValley.Farming
{
    public class FarmPlotTile : MonoBehaviour, IInteractable
    {
        public enum PlotState
        {
            Empty,
            Growing,
            ReadyToHarvest
        }

        public const string FertilizerItemId = "fertilizer";

        private static readonly HashSet<FarmPlotTile> ActivePlots = new HashSet<FarmPlotTile>();
        private static int _lastDayGrewCount;
        private static int _lastProcessedDay = -1;

        public static (int grew, int ready) GetOvernightSummary()
        {
            int readyCount = 0;
            foreach (FarmPlotTile plot in ActivePlots)
            {
                if (plot != null && plot.State == PlotState.ReadyToHarvest)
                    readyCount++;
            }
            return (_lastDayGrewCount, readyCount);
        }

        [Header("Stamina Costs")]
        [SerializeField, Min(0)] private int plantStaminaCost = 3;
        [SerializeField, Min(0)] private int waterStaminaCost = 2;
        [SerializeField, Min(0)] private int harvestStaminaCost = 2;

        [Header("Soil & Crop Visuals")]
        [SerializeField] private Color drySoilMultiplier = Color.white;
        [SerializeField] private Color wateredSoilMultiplier = new Color(0.50f, 0.40f, 0.33f, 1f);
        [SerializeField] private float cropYOffset = 0.05f;

        [Header("Crop Grid (Rows x Columns)")]
        [SerializeField, Min(1)] private int cropRows = 3;
        [SerializeField, Min(1)] private int cropColumns = 3;
        [SerializeField, Min(0.2f)] private float rowSpacing = 1.25f;
        [SerializeField, Min(0.2f)] private float columnSpacing = 1.25f;

        public PlotState State { get; private set; } = PlotState.Empty;
        public ItemDefinition PlantedSeed { get; private set; }
        public int DaysGrown { get; private set; }
        public bool IsWatered { get; private set; }

        private struct SoilMatState
        {
            public Material mat;
            public bool hasBaseColor;
            public Color origBaseColor;
            public bool hasColor;
            public Color origColor;
        }

        private readonly List<SoilMatState> _soilMats = new List<SoilMatState>();
        private readonly List<Material> _ownedMaterials = new List<Material>();
        private GameObject _cropRoot;
        private bool _subscribedToTime;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");

        public string InteractionPrompt
        {
            get
            {
                ItemDefinition held = PlayerInventory.Instance != null ? PlayerInventory.Instance.SelectedItem : null;
                switch (State)
                {
                    case PlotState.Empty:
                        if (held != null && held.category == ItemCategory.Seed)
                            return $"[E] Plant {held.displayName}";
                        return "Empty Plot - Select Seeds (1-9) to plant";

                    case PlotState.Growing:
                        string cropName = GetCropDisplayName();
                        int reqDays = PlantedSeed != null ? Mathf.Max(1, PlantedSeed.growthDays) : 1;
                        if (IsFertilizerItem(held))
                            return $"[E] Use {held.displayName} (Instant Grow {cropName})";
                        if (!IsWatered)
                        {
                            if (held != null && held.itemId == WaterSourceInteractable.WateringCanItemId)
                                return $"[E] Water {cropName} ({DaysGrown}/{reqDays}d)";
                            return $"{cropName} needs water - Equip Watering Can (1) or Fertilizer";
                        }
                        return $"{cropName} (Watered - {DaysGrown}/{reqDays}d)";

                    case PlotState.ReadyToHarvest:
                        return $"[E] Harvest {GetCropDisplayName()}";
                }
                return string.Empty;
            }
        }

        private void Awake()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;

                Material[] mats = r.materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    _ownedMaterials.Add(mat);

                    SoilMatState st = new SoilMatState
                    {
                        mat = mat,
                        hasBaseColor = mat.HasProperty(BaseColorProp),
                        hasColor = mat.HasProperty(ColorProp)
                    };
                    if (st.hasBaseColor) st.origBaseColor = mat.GetColor(BaseColorProp);
                    if (st.hasColor) st.origColor = mat.GetColor(ColorProp);
                    _soilMats.Add(st);
                }
            }
        }

        private void OnEnable()
        {
            ActivePlots.Add(this);
        }

        private void OnDisable()
        {
            ActivePlots.Remove(this);
        }

        private void Start()
        {
            if (GameTimeManager.Instance != null)
            {
                GameTimeManager.Instance.OnDayChanged += HandleDayChanged;
                _subscribedToTime = true;
            }
            UpdateSoilVisual();
        }

        private void OnDestroy()
        {
            if (_subscribedToTime && GameTimeManager.Instance != null)
                GameTimeManager.Instance.OnDayChanged -= HandleDayChanged;

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                    Destroy(_ownedMaterials[i]);
            }
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            return true;
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (interactor == null) return;

            PlayerInventory inv = interactor.Inventory;
            PlayerEconomyAndStamina econ = interactor.EconomyAndStamina;
            ItemDefinition held = inv != null ? inv.SelectedItem : null;

            switch (State)
            {
                case PlotState.Empty:
                    TryPlant(inv, econ, held);
                    break;
                case PlotState.Growing:
                    if (IsFertilizerItem(held))
                        TryFertilize(inv, econ, held);
                    else
                        TryWater(econ, held);
                    break;
                case PlotState.ReadyToHarvest:
                    TryHarvest(inv, econ);
                    break;
            }
        }

        private void TryPlant(PlayerInventory inv, PlayerEconomyAndStamina econ, ItemDefinition held)
        {
            if (held == null || held.category != ItemCategory.Seed)
            {
                if (econ != null) econ.Notify("Select a Seed packet (1-9) to plant here.");
                return;
            }

            if (econ != null && !econ.HasStamina(plantStaminaCost))
            {
                econ.Notify("Too tired to plant! Eat food or sleep.");
                return;
            }

            if (inv == null || !inv.RemoveFromSelectedSlot(1))
                return;

            if (econ != null) econ.SpendStamina(plantStaminaCost);

            PlantedSeed = held;
            DaysGrown = 0;
            IsWatered = false;
            State = PlotState.Growing;

            SpawnCropVisual(held);
            UpdateSoilVisual();
            FirstPersonHeldItem.Instance?.PlayUseAnimation(false);

            if (econ != null)
                econ.Notify($"Planted {held.displayName}! Water it so it grows overnight.");
        }

        private void TryWater(PlayerEconomyAndStamina econ, ItemDefinition held)
        {
            if (IsWatered)
            {
                if (econ != null) econ.Notify("Already watered today. Sleep to let it grow!");
                return;
            }

            if (held == null || held.itemId != WaterSourceInteractable.WateringCanItemId)
            {
                if (econ != null) econ.Notify("Select your Watering Can (Slot 1) to water this crop.");
                return;
            }

            WateringCanState can = WateringCanState.Instance;
            if (can == null || !can.HasWater)
            {
                if (econ != null) econ.Notify("Watering Can is empty! Refill at a well.");
                return;
            }

            if (econ != null && !econ.HasStamina(waterStaminaCost))
            {
                econ.Notify("Too tired to water! Eat food or sleep.");
                return;
            }

            if (!can.UseWater(1))
            {
                if (econ != null) econ.Notify("Watering Can is empty! Refill at a well.");
                return;
            }

            if (econ != null) econ.SpendStamina(waterStaminaCost);

            IsWatered = true;
            UpdateSoilVisual();
            FirstPersonHeldItem.Instance?.PlayUseAnimation(true);

            if (econ != null)
                econ.Notify($"Watered {GetCropDisplayName()} ({can.CurrentWater}/{can.MaxWater} water left)");
        }

        private void TryFertilize(PlayerInventory inv, PlayerEconomyAndStamina econ, ItemDefinition held)
        {
            if (inv == null || !inv.RemoveFromSelectedSlot(1))
                return;

            int req = PlantedSeed != null ? Mathf.Max(1, PlantedSeed.growthDays) : 1;
            DaysGrown = req;
            State = PlotState.ReadyToHarvest;
            IsWatered = false;

            UpdateSoilVisual();
            UpdateCropVisualScale();
            FirstPersonHeldItem.Instance?.PlayUseAnimation(false);

            if (econ != null)
                econ.Notify($"Fertilized {GetCropDisplayName()}! Ready to harvest now.");
        }

        private static bool IsFertilizerItem(ItemDefinition item)
        {
            return item != null && (item.category == ItemCategory.Fertilizer || item.itemId == FertilizerItemId);
        }

        private void TryHarvest(PlayerInventory inv, PlayerEconomyAndStamina econ)
        {
            ItemDefinition yield = (PlantedSeed != null && PlantedSeed.harvestItem != null)
                ? PlantedSeed.harvestItem
                : PlantedSeed;

            if (yield == null) return;

            if (econ != null && !econ.HasStamina(harvestStaminaCost))
            {
                econ.Notify("Too tired to harvest! Eat food or sleep.");
                return;
            }

            int harvestCount = Mathf.Max(1, cropRows * cropColumns);
            if (inv == null || !inv.AddItem(yield, harvestCount))
            {
                if (econ != null) econ.Notify("Inventory is full!");
                return;
            }

            if (econ != null)
            {
                econ.SpendStamina(harvestStaminaCost);
                econ.Notify($"Harvested +{harvestCount} {yield.displayName}!");
            }

            if (_cropRoot != null)
            {
                Destroy(_cropRoot);
                _cropRoot = null;
            }

            PlantedSeed = null;
            DaysGrown = 0;
            IsWatered = false;
            State = PlotState.Empty;
            UpdateSoilVisual();
            FirstPersonHeldItem.Instance?.PlayUseAnimation(false);
        }

        private void HandleDayChanged(int day)
        {
            if (day != _lastProcessedDay)
            {
                _lastProcessedDay = day;
                _lastDayGrewCount = 0;
            }

            if (day > 1 && State == PlotState.Growing && IsWatered)
            {
                DaysGrown++;
                _lastDayGrewCount++;
                int req = PlantedSeed != null ? Mathf.Max(1, PlantedSeed.growthDays) : 1;
                if (DaysGrown >= req)
                    State = PlotState.ReadyToHarvest;
            }

            IsWatered = false;
            UpdateSoilVisual();
            UpdateCropVisualScale();
        }

        private void SpawnCropVisual(ItemDefinition seed)
        {
            if (_cropRoot != null)
                Destroy(_cropRoot);

            _cropRoot = new GameObject("CropCluster");
            _cropRoot.transform.SetParent(transform, false);
            _cropRoot.transform.localPosition = new Vector3(0f, cropYOffset, 0f);

            int rows = Mathf.Max(1, cropRows);
            int cols = Mathf.Max(1, cropColumns);
            float halfR = (rows - 1) * 0.5f;
            float halfC = (cols - 1) * 0.5f;

            for (int r = 0; r < rows; r++)
            {
                float z = (r - halfR) * rowSpacing;
                for (int c = 0; c < cols; c++)
                {
                    float x = (c - halfC) * columnSpacing;
                    GameObject part;
                    if (seed.cropVisualPrefab != null)
                    {
                        part = Instantiate(seed.cropVisualPrefab, _cropRoot.transform);
                        Collider[] colsInChild = part.GetComponentsInChildren<Collider>(true);
                        for (int ci = 0; ci < colsInChild.Length; ci++)
                        {
                            if (colsInChild[ci] != null) Destroy(colsInChild[ci]);
                        }
                    }
                    else
                    {
                        part = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                        part.transform.SetParent(_cropRoot.transform, false);
                        Collider col = part.GetComponent<Collider>();
                        if (col != null) Destroy(col);
                        Renderer rend = part.GetComponent<Renderer>();
                        if (rend != null && seed.harvestItem != null)
                            rend.material.color = seed.harvestItem.accentColor;
                    }

                    part.transform.localPosition = new Vector3(x, 0f, z);
                    part.transform.localRotation = Quaternion.Euler(0f, (r * cols + c) * 43f, 0f);
                }
            }

            UpdateCropVisualScale();
        }

        private void UpdateCropVisualScale()
        {
            if (_cropRoot == null) return;

            float req = PlantedSeed != null ? Mathf.Max(1f, PlantedSeed.growthDays) : 1f;
            float progress = State == PlotState.ReadyToHarvest ? 1f : Mathf.Clamp01(DaysGrown / req);
            float scale = State == PlotState.ReadyToHarvest ? 1.05f : Mathf.Lerp(0.32f, 0.80f, progress);
            _cropRoot.transform.localScale = Vector3.one * scale;
        }

        private void UpdateSoilVisual()
        {
            Color mult = IsWatered ? wateredSoilMultiplier : drySoilMultiplier;
            for (int i = 0; i < _soilMats.Count; i++)
            {
                SoilMatState st = _soilMats[i];
                if (st.mat == null) continue;

                if (st.hasBaseColor)
                    st.mat.SetColor(BaseColorProp, st.origBaseColor * mult);
                if (st.hasColor)
                    st.mat.SetColor(ColorProp, st.origColor * mult);
            }
        }

        private string GetCropDisplayName()
        {
            if (PlantedSeed == null) return "Crop";
            if (PlantedSeed.harvestItem != null) return PlantedSeed.harvestItem.displayName;
            return PlantedSeed.displayName;
        }
    }
}
