using InventoryMvcApp.Data;
using InventoryMvcApp.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace InventoryMvcApp.Controllers;

public class BorrowRecordsController : Controller
{
    private readonly InventoryDbContext _context;
    public BorrowRecordsController(InventoryDbContext context) => _context = context;

    public async Task<IActionResult> Index()
    {
        var records = await _context.BorrowRecords
            .Include(r => r.Borrower)
            .Include(r => r.Equipment)
            .OrderByDescending(r => r.BorrowDate)
            .ToListAsync();
        return View(records);
    }

    public async Task<IActionResult> Create()
    {
        await PopulateDropdowns();
        return View(new BorrowRecord { BorrowDate = DateTime.Today, Quantity = 1 });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BorrowRecord record)
    {
        var equipment = await _context.Equipments.FindAsync(record.EquipmentId);
        if (equipment == null)
        {
            ModelState.AddModelError("EquipmentId", "Selected equipment was not found.");
        }
        else if (!equipment.IsOperational)
        {
            ModelState.AddModelError(string.Empty, $"Cannot borrow '{equipment.ItemName}' because it is currently Under Repair.");
        }
        else if (equipment.AvailableStock < record.Quantity)
        {
            ModelState.AddModelError(string.Empty, $"Insufficient stock for '{equipment.ItemName}'. Available: {equipment.AvailableStock}, Requested: {record.Quantity}.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateDropdowns(record.BorrowerId, record.EquipmentId);
            return View(record);
        }

        equipment!.AvailableStock -= record.Quantity;
        record.IsReturned = false;
        _context.BorrowRecords.Add(record);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id)
    {
        var record = await _context.BorrowRecords
            .Include(r => r.Equipment)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (record == null) return NotFound();

        if (!record.IsReturned)
        {
            record.IsReturned = true;
            if (record.Equipment != null)
            {
                record.Equipment.AvailableStock += record.Quantity;
            }
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var record = await _context.BorrowRecords
            .Include(r => r.Borrower)
            .Include(r => r.Equipment)
            .FirstOrDefaultAsync(r => r.Id == id);
        return record == null ? NotFound() : View(record);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var record = await _context.BorrowRecords
            .Include(r => r.Equipment)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (record != null)
        {
            if (!record.IsReturned && record.Equipment != null)
            {
                record.Equipment.AvailableStock += record.Quantity;
            }
            _context.BorrowRecords.Remove(record);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateDropdowns(int? borrowerId = null, int? equipmentId = null)
    {
        ViewBag.BorrowerId = new SelectList(await _context.Borrowers.ToListAsync(), "Id", "FullName", borrowerId);
        ViewBag.EquipmentId = new SelectList(await _context.Equipments.ToListAsync(), "Id", "ItemName", equipmentId);
    }
}
